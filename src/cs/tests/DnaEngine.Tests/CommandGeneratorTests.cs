// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.DnaEngine.SourceGenerators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     Snippets compiled with <see cref="CommandGenerator" />: its compile errors, and code that compiles. What the generated commands do is
///     in <see cref="GeneratedCommandTests" />.
/// </summary>
public sealed class CommandGeneratorTests
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(x => MetadataReference.CreateFromFile(x)),
        MetadataReference.CreateFromFile(typeof(DeveloperCommandAttribute).Assembly.Location)
    ];

    [Fact]
    public void CommandsOfEachKindCompile()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            namespace Game.Settings;

            internal enum Quality { Low, Medium, High }

            internal sealed partial class Options
            {
                [DeveloperCommand("Loads a model")]
                private bool Load(string path) => path.Length > 0;

                [DeveloperCommand("How fast the game runs", Minimum = 0, Maximum = 4)]
                private void Speed(float factor = 1, Quality quality = Quality.High, bool isOn = true, int? seed = null) { }

                [DeveloperCommand("Waits")]
                private void Wait(in TimeSpan time) { }

                [GameCommand("Whether the game is paused")]
                public bool IsPaused { get; set; }

                [DeveloperCommand("The quality of shadows", Menu = "Rendering/Shadows")]
                public Quality ShadowQuality { get; set; }

                [DeveloperCommand("How loud it is", Minimum = 0, Maximum = 1, Step = 0.05)]
                public double Volume { get; set; }

                [DeveloperCommand("How many there are")]
                public int Count { get; private set; }

                [DeveloperCommand("The player's name")]
                public string Name { get; set; } = "";

                [DeveloperCommand("A delay")]
                public TimeSpan? Delay { get; set; }

                [DeveloperCommand("Where the camera is")]
                public Vector3 Position => default;

                [DeveloperCommand("Something of no type that's known")]
                public object Thing => new();

                [DeveloperCommand("When it's made")]
                public int Seed { get; init; }

                [GameCommand("The frames drawn")]
                private static int Frames => 1;

                [DeveloperCommand("A keyword")]
                private void @event() { }
            }
            """);

        Assert.Empty(diagnostics);
        var generatedSource = Assert.Single(generatedSources);
        Assert.Contains("namespace Game.Settings;", generatedSource, StringComparison.Ordinal);
        Assert.Contains("partial class Options : global::bottlenoselabs.DnaEngine.ICommandProvider", generatedSource, StringComparison.Ordinal);
        Assert.Contains("if (global::bottlenoselabs.DnaEngine.Commands.IsEnabledDeveloperCommands)", generatedSource, StringComparison.Ordinal);

        // Sealed, so no class adds to its commands
        Assert.DoesNotContain("__AddCommands", generatedSource, StringComparison.Ordinal);
    }

    [Fact]
    public void CommandsOfAGenericClassAndOfAClassInItCompile()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            internal partial class Level<T>
                where T : ISpanParsable<T>
            {
                [DeveloperCommand("A value of the level's type")]
                private T Value { get; set; } = default!;

                internal partial record Spawner
                {
                    [DeveloperCommand("Spawns some")]
                    private void Spawn(int count) { }
                }
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Equal(2, generatedSources.Length);
    }

    [Fact]
    public void CommandsOfADerivedClassAddToThoseOfItsBaseClass()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            internal partial class Weapon
            {
                [DeveloperCommand("Fires")]
                protected void Fire() { }
            }

            internal class Gun : Weapon;

            internal sealed partial class Pistol : Gun
            {
                [DeveloperCommand("Reloads")]
                private void Reload() { }
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Equal(2, generatedSources.Length);
        Assert.Contains(generatedSources, x => x.Contains("protected virtual void __AddCommands(", StringComparison.Ordinal));
        Assert.Contains(generatedSources, x => x.Contains("base.__AddCommands(commands);", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Load", "load")]
    [InlineData("HologramYaw", "hologram-yaw")]
    [InlineData("IOStream", "io-stream")]
    [InlineData("VRAM", "vram")]
    [InlineData("Load3DModel", "load3d-model")]
    [InlineData("Player2Health", "player2-health")]
    [InlineData("MAX_SPEED", "max-speed")]
    [InlineData("_speed", "speed")]
    public void CommandsAreNamedAfterTheirMembersInKebabCase(string memberName, string commandName)
    {
        Assert.Equal(commandName, CommandGenerator.ToKebabCase(memberName));
    }

    [Fact]
    public void ClassNotPartialIsAnError()
    {
        AssertError("BLDNA0006", """internal class Game { [DeveloperCommand("Runs")] private void Run() { } }""");
    }

    [Fact]
    public void ClassInANonPartialClassIsAnError()
    {
        AssertError("BLDNA0006", """internal class Outer { internal partial class Game { [DeveloperCommand("Runs")] private void Run() { } } }""");
    }

    [Fact]
    public void StructIsAnError()
    {
        AssertError("BLDNA0007", """internal partial struct Game { [DeveloperCommand("Runs")] private void Run() { } }""");
    }

    [Fact]
    public void StaticClassIsAnError()
    {
        AssertError("BLDNA0007", """internal static partial class Game { [DeveloperCommand("Runs")] private static void Run() { } }""");
    }

    [Theory]
    [InlineData("""[DeveloperCommand("Runs")] private void Run<T>() { }""")]
    [InlineData("""[DeveloperCommand("Runs")] private void Run(ref int count) { }""")]
    [InlineData("""[DeveloperCommand("Runs")] private void Run(params string[] words) { }""")]
    [InlineData("""[DeveloperCommand("Runs")] private Span<int> Run() => default;""")]
    [InlineData("""[DeveloperCommand("A count")] private int this[int index] => index;""")]
    [InlineData("""[DeveloperCommand("A count")] private int Count { set { } }""")]
    public void MemberThatCantBeACommandIsAnError(string member)
    {
        AssertError("BLDNA0008", $$"""internal partial class Game { {{member}} }""");
    }

    [Fact]
    public void ParameterOfAnUnsupportedTypeIsAnError()
    {
        AssertError("BLDNA0009", """internal partial class Game { [DeveloperCommand("Runs")] private void Run(object thing) { } }""");
    }

    [Fact]
    public void PropertyThatCanBeSetOfAnUnsupportedTypeIsAnError()
    {
        AssertError("BLDNA0010", """internal partial class Game { [DeveloperCommand("A thing")] private object Thing { get; set; } = new(); }""");
    }

    [Theory]
    [InlineData("""[DeveloperCommand("Runs", Name = "run fast")] private void Run() { }""")]
    [InlineData("""[DeveloperCommand("Runs", Name = "")] private void Run() { }""")]
    [InlineData("""[DeveloperCommand("Helps")] private void Help() { }""")]
    public void InvalidNameIsAnError(string member)
    {
        AssertError("BLDNA0011", $$"""internal partial class Game { {{member}} }""");
    }

    [Fact]
    public void TwoCommandsWithTheSameNameAreAnError()
    {
        AssertError(
            "BLDNA0012",
            """internal partial class Game { [DeveloperCommand("Runs")] private void Run() { } [GameCommand("Goes", Name = "RUN")] private void Go() { } }""");
    }

    [Fact]
    public void BothAttributesAreAnError()
    {
        AssertError("BLDNA0013", """internal partial class Game { [DeveloperCommand("Runs")] [GameCommand("Runs")] private void Run() { } }""");
    }

    // The error, alone: the code that's generated anyway, without the command, adds none
    private static void AssertError(string id, string source)
    {
        var (diagnostics, _) = Compile(source);

        var diagnostic = Assert.Single(diagnostics, x => x.Severity == DiagnosticSeverity.Error);
        Assert.Equal(id, diagnostic.Id);
        Assert.NotEqual(Location.None, diagnostic.Location);
    }

    /// <summary>
    ///     Compiles <paramref name="source" /> with the generator.
    /// </summary>
    /// <returns>The errors and warnings, the generator's and the compiler's, and the generated sources.</returns>
    private static (ImmutableArray<Diagnostic> Diagnostics, ImmutableArray<string> GeneratedSources) Compile(string source)
    {
        const string usings = """
                              using System;
                              using System.Numerics;
                              using bottlenoselabs.DnaEngine;

                              """;
        var compilation = CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText(usings + source, new CSharpParseOptions(LanguageVersion.Latest), "Snippet.cs", cancellationToken: TestContext.Current.CancellationToken)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var driver = CSharpGeneratorDriver.Create(new CommandGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics, TestContext.Current.CancellationToken);

        var diagnostics = generatorDiagnostics
            .Concat(outputCompilation.GetDiagnostics(TestContext.Current.CancellationToken))
            .Where(x => x.Severity >= DiagnosticSeverity.Warning)
            .ToImmutableArray();
        var generatedSources = driver.GetRunResult().GeneratedTrees
            .Select(x => x.GetText(TestContext.Current.CancellationToken).ToString())
            .ToImmutableArray();
        return (diagnostics, generatedSources);
    }
}
