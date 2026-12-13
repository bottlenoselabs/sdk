// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.DnaEngine.SourceGenerators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class ComponentInspectionGeneratorTests
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(x => MetadataReference.CreateFromFile(x)),
        MetadataReference.CreateFromFile(typeof(ISystem).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(StringName).Assembly.Location)
    ];

    [Fact]
    public void AComponentThatTheGameCreatesIsInspected()
    {
        var (diagnostics, source) = Compile(
            """
            namespace Game;

            internal record struct Player(float Yaw, Vector2 WalkDirection)
            {
                public readonly Vector3 Forward => new(MathF.Sin(Yaw), 0, -MathF.Cos(Yaw));
            }

            internal static class Start
            {
                public static void Run(World world)
                {
                    world.Create(new Player(0, Vector2.Zero));
                }
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Contains("file sealed class ComponentInspection0 : global::bottlenoselabs.DnaEngine.ComponentInspection<global::Game.Player>", source, StringComparison.Ordinal);
        Assert.Contains("var value0 = component.Yaw;", source, StringComparison.Ordinal);
        Assert.Contains("if (inspector.Edit(\"Yaw\", ref value0, false))", source, StringComparison.Ordinal);
        Assert.Contains("component = component with { Yaw = value0 };", source, StringComparison.Ordinal);
        Assert.Contains("if (inspector.Edit(\"WalkDirection\", ref value1, false))", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Forward", source, StringComparison.Ordinal);
        Assert.Contains("[global::System.Runtime.CompilerServices.ModuleInitializer]", source, StringComparison.Ordinal);
        Assert.Contains("if (!global::bottlenoselabs.DnaEngine.ComponentInspections.IsEnabled)", source, StringComparison.Ordinal);
        Assert.Contains("global::bottlenoselabs.DnaEngine.ComponentInspections.Add(new ComponentInspection0());", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ComponentsThatSystemsUseAreInspected()
    {
        var (diagnostics, source) = Compile(
            """
            namespace Game;

            internal record struct Health(int Points);
            internal record struct Target(Vector3 Position);
            internal struct Frozen;

            [Without<Frozen>]
            internal partial struct HealSystem : ISystem
            {
                public ReadOnlyComponents<Target> Targets;

                public void Execute(ref Health health, in FrameTime time)
                {
                    health.Points++;
                }
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Contains("ComponentInspection<global::Game.Health>", source, StringComparison.Ordinal);
        Assert.Contains("ComponentInspection<global::Game.Target>", source, StringComparison.Ordinal);
        Assert.Contains("ComponentInspection<global::bottlenoselabs.DnaEngine.FrameTime>", source, StringComparison.Ordinal);
        Assert.Contains("_ = inspector.Edit(\"DeltaTime\", ref value0, true);", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Frozen", source, StringComparison.Ordinal);
    }

    [Fact]
    public void EachMemberIsEditedAsWhatItIs()
    {
        var (diagnostics, source) = Compile(
            """
            namespace Game;

            internal enum Team
            {
                Red,
                Blue = 4
            }

            internal struct Seed
            {
                public uint Value;
            }

            internal struct Ship
            {
                public byte Lives;
                public ulong Score;
                public Team Team;
                public readonly int Id;
                public Entity Target;
                public StringName Callsign;
                public Seed Seed;
                private float _fuel;

                public Ship(int id)
                {
                    Id = id;
                }

                public float Speed { get; init; }
            }

            internal static class Start
            {
                public static void Run(World world)
                {
                    world.Create(new Ship(1));
                }
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Contains("var value0 = (int)component.Lives;", source, StringComparison.Ordinal);
        Assert.Contains("component = component with { Lives = (byte)global::System.Math.Clamp(value0, byte.MinValue, byte.MaxValue) };", source, StringComparison.Ordinal);
        Assert.Contains("var value1 = (long)global::System.Math.Min(component.Score, (ulong)long.MaxValue);", source, StringComparison.Ordinal);
        Assert.Contains("component = component with { Score = (ulong)global::System.Math.Max(value1, 0L) };", source, StringComparison.Ordinal);
        Assert.Contains("private static readonly string[] Names2 = [\"Red\", \"Blue\"];", source, StringComparison.Ordinal);
        Assert.Contains("private static readonly long[] Values2 = [0L, 4L];", source, StringComparison.Ordinal);
        Assert.Contains("if (inspector.EditEnum(\"Team\", ref value2, Names2, Values2, false))", source, StringComparison.Ordinal);
        Assert.Contains("component = component with { Team = (global::Game.Team)value2 };", source, StringComparison.Ordinal);
        Assert.Contains("_ = inspector.Edit(\"Id\", ref value3, true);", source, StringComparison.Ordinal);
        Assert.Contains("if (inspector.Edit(\"Target\", ref value4, false))", source, StringComparison.Ordinal);
        Assert.Contains("if (inspector.Edit(\"Callsign\", ref value5, false))", source, StringComparison.Ordinal);
        Assert.Contains("inspector.ShowUnknown(\"Seed\", \"Seed\");", source, StringComparison.Ordinal);
        Assert.Contains("if (inspector.Edit(\"Speed\", ref value7, false))", source, StringComparison.Ordinal);
        Assert.DoesNotContain("_fuel", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ATransformBringsItsWorldTransform()
    {
        var (diagnostics, source) = Compile(
            """
            internal static class Start
            {
                public static void Run(World world)
                {
                    world.Create(new Transform3D(), new Camera3D());
                }
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Contains("ComponentInspection<global::bottlenoselabs.DnaEngine.Transform3D>", source, StringComparison.Ordinal);
        Assert.Contains("ComponentInspection<global::bottlenoselabs.DnaEngine.WorldTransform3D>", source, StringComparison.Ordinal);
        Assert.Contains("ComponentInspection<global::bottlenoselabs.DnaEngine.Camera3D>", source, StringComparison.Ordinal);
        Assert.Contains("if (inspector.Edit(\"Matrix\", ref value0, false))", source, StringComparison.Ordinal);
        Assert.Contains("if (inspector.Edit(\"FieldOfView\", ref value0, false))", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ComponentsThatItCantReachOrNameAreLeftOut()
    {
        var (diagnostics, source) = Compile(
            """
            internal sealed class Spawner
            {
                public void Run<T>(World world, Entity entity)
                    where T : unmanaged
                {
                    world.Set(entity, new Secret(1));
                    world.Add<T>(entity);
                    world.Set(entity, new StringName("Spawner"u8));
                    world.SetParent(entity, entity);
                }

                private record struct Secret(int Value);
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Empty(source);
    }

    private static (ImmutableArray<Diagnostic> Diagnostics, string Source) Compile(string source)
    {
        const string usings = """
                              using System;
                              using System.Numerics;
                              using bottlenoselabs.DnaEngine;
                              using bottlenoselabs.Sdk.Game.Dna.Framework;

                              """;
        var compilation = CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText(usings + source, new CSharpParseOptions(LanguageVersion.Latest), "Snippet.cs", cancellationToken: TestContext.Current.CancellationToken)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
                .WithSpecificDiagnosticOptions([new KeyValuePair<string, ReportDiagnostic>("CS0649", ReportDiagnostic.Suppress), new KeyValuePair<string, ReportDiagnostic>("CS0169", ReportDiagnostic.Suppress)]));

        var driver = CSharpGeneratorDriver.Create(new SystemGenerator(), new JobGenerator(), new ComponentInspectionGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics, TestContext.Current.CancellationToken);

        var diagnostics = generatorDiagnostics
            .Concat(outputCompilation.GetDiagnostics(TestContext.Current.CancellationToken))
            .Where(x => x.Severity >= DiagnosticSeverity.Warning)
            .ToImmutableArray();
        var inspections = driver.GetRunResult().GeneratedTrees
            .Where(x => x.FilePath.EndsWith("ComponentInspections.g.cs", StringComparison.Ordinal))
            .Select(x => x.GetText(TestContext.Current.CancellationToken).ToString())
            .SingleOrDefault() ?? string.Empty;
        return (diagnostics, inspections);
    }
}
