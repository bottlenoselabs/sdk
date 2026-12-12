// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using bottlenoselabs.DnaEngine.SourceGenerators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class ReadOnlyReferenceAnalyzerTests
{
    private const string Components =
        """
        internal record struct Health(int Points)
        {
            public void Hurt(int damage)
            {
                Points -= damage;
            }

            public readonly bool IsAlive()
            {
                return Points > 0;
            }
        }

        internal struct Player
        {
            public Health Health;
        }

        internal readonly record struct Armor(int Points)
        {
            public int Absorb(int damage)
            {
                return damage - Points;
            }
        }

        """;

    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(x => MetadataReference.CreateFromFile(x)),
        MetadataReference.CreateFromFile(typeof(World).Assembly.Location)
    ];

    [Fact]
    public void AMethodThatCanChangeAComponentIsAWarningOnAReadOnlyReference()
    {
        var diagnostics = Analyze(
            """
            internal static class Game
            {
                public static void Update(
                    World world,
                    Entity entity,
                    ReadOnlyComponents<Health> healths,
                    in Health health,
                    in Player player,
                    ReadOnlySpan<Health> column)
                {
                    world.Get<Health>(entity).Hurt(1);
                    healths.Get(entity).Hurt(2);
                    health.Hurt(3);
                    player.Health.Hurt(4);
                    column[0].Hurt(5);
                    ref readonly var same = ref world.Get<Health>(entity);
                    same.Hurt(6);
                    (same).Hurt(7);
                }
            }
            """);

        Assert.All(diagnostics, diagnostic => Assert.Equal("BLDNA0025", diagnostic.Id));
        Assert.Equal(
            [
                "world.Get<Health>(entity).Hurt(1)",
                "healths.Get(entity).Hurt(2)",
                "health.Hurt(3)",
                "player.Health.Hurt(4)",
                "column[0].Hurt(5)",
                "same.Hurt(6)",
                "(same).Hurt(7)"
            ],
            diagnostics.Select(x => x.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(x.Location.SourceSpan)));
        Assert.Equal(
            "'Hurt' can change the 'Health' that it's called on, which is read-only here, so it changes a copy: take the 'Health' by ref, such as with World.GetRef or a ref parameter, or make 'Hurt' readonly if it changes nothing",
            diagnostics[0].GetMessage(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void AMethodOnAReferenceToWriteOrOneThatChangesNothingIsNot()
    {
        var diagnostics = Analyze(
            """
            internal static class Game
            {
                public static bool Update(
                    World world,
                    Entity entity,
                    Components<Health> healths,
                    ref Health health,
                    in Health other,
                    in Armor armor,
                    Health copy,
                    Span<Health> column)
                {
                    world.GetRef<Health>(entity).Hurt(1);
                    healths.Get(entity).Hurt(2);
                    health.Hurt(3);
                    copy.Hurt(4);
                    column[0].Hurt(5);
                    ref var same = ref world.GetRef<Health>(entity);
                    same.Hurt(6);
                    var isAlive = world.Get<Health>(entity).IsAlive() && other.IsAlive();
                    var text = other.ToString() + world.Get<Health>(entity).GetHashCode();
                    return isAlive && armor.Absorb(2) > 0 && other.Equals(copy) && text.Length > 0;
                }
            }
            """);

        Assert.Empty(diagnostics);
    }

    private static ImmutableArray<Diagnostic> Analyze(string source)
    {
        const string usings = """
                              using System;
                              using bottlenoselabs.DnaEngine;

                              """;
        var compilation = CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText(usings + Components + source, new CSharpParseOptions(LanguageVersion.Latest), "Snippet.cs", cancellationToken: TestContext.Current.CancellationToken)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        Assert.Empty(compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(x => x.Severity == DiagnosticSeverity.Error));

        var analyzed = compilation.WithAnalyzers([new ReadOnlyReferenceAnalyzer()], new AnalyzerOptions([]));
        return analyzed.GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken).GetAwaiter().GetResult()
            .OrderBy(x => x.Location.SourceSpan.Start)
            .ToImmutableArray();
    }
}
