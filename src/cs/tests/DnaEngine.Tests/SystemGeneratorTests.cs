// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.DnaEngine.SourceGenerators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class SystemGeneratorTests
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(x => MetadataReference.CreateFromFile(x)),
        MetadataReference.CreateFromFile(typeof(ISystem).Assembly.Location)
    ];

    [Fact]
    public void ASystemGetsItsQueryAndALoopThatCallsExecute()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            namespace Game.Particles;

            internal record struct Position(Vector2 Value);
            internal record struct Velocity(Vector2 Value);
            internal struct Frozen;

            [DontFragment]
            internal record struct Burning(float Seconds);

            [Without<Frozen>]
            internal partial struct MoveSystem : ISystem
            {
                public ReadOnlyComponents<Position> Positions;
                public JobData<int> Counts;
                public float Speed;

                public void Execute(
                    Entity entity,
                    ref Position position,
                    in Velocity velocity,
                    in FrameTime time,
                    in Burning burning,
                    WorldChanges changes)
                {
                    position.Value += velocity.Value * time.DeltaSeconds * Speed;
                }
            }
            """);

        Assert.Empty(diagnostics);
        var generatedSource = Assert.Single(generatedSources);
        Assert.Contains("namespace Game.Particles;", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__query.Write<global::Game.Particles.Position>();", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__query.Read<global::Game.Particles.Velocity>();", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__query.Read<global::bottlenoselabs.DnaEngine.FrameTime>();", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__query.Read<global::Game.Particles.Burning>();", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__query.UseChanges();", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__query.Without<global::Game.Particles.Frozen>();", generatedSource, StringComparison.Ordinal);
        Assert.Contains("var __column1 = __chunk.GetColumn<global::Game.Particles.Position>(0);", generatedSource, StringComparison.Ordinal);
        Assert.Contains("var __column2 = __chunk.GetReadOnlyColumn<global::Game.Particles.Velocity>(1);", generatedSource, StringComparison.Ordinal);
        Assert.Contains("ref readonly var __singleton3 = ref __chunk.GetSingleton<global::bottlenoselabs.DnaEngine.FrameTime>();", generatedSource, StringComparison.Ordinal);
        Assert.Contains("ref readonly var __sparse4 = ref __chunk.FindSparse<global::Game.Particles.Burning>(__entity);", generatedSource, StringComparison.Ordinal);
        Assert.Contains("Execute(__entity, ref __column1[__row], in __column2[__row], in __singleton3, in __sparse4, __changes);", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__list.Read(this.Positions);", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__list.Write(this.Counts);", generatedSource, StringComparison.Ordinal);
        Assert.DoesNotContain("Speed", generatedSource, StringComparison.Ordinal);
    }

    [Fact]
    public void AJobListsTheComponentsAndRelationshipsThatItUses()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            internal record struct Health(int Points);

            [Relationship]
            internal struct Likes;

            internal partial struct HealJob : IJob
            {
                public Components<Health> Healths;
                public ReadOnlyRelationships<Likes> Likes;
                public ReadOnlyHierarchy Hierarchy;

                public void Execute()
                {
                }
            }
            """);

        Assert.Empty(diagnostics);
        var generatedSource = Assert.Single(generatedSources);
        Assert.Contains("__list.Write(this.Healths);", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__list.Read(this.Likes);", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__list.Read(this.Hierarchy);", generatedSource, StringComparison.Ordinal);
    }

    [Fact]
    public void ASystemAsksItsQueryForTheChangesOfAComponent()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            internal record struct Position(Vector2 Value);
            internal record struct Cell(int X, int Y);

            [Changed<Position>]
            internal partial struct FindCellSystem : ISystem
            {
                public void Execute(in Position position, ref Cell cell)
                {
                    cell = new Cell((int)position.Value.X, (int)position.Value.Y);
                }
            }
            """);

        Assert.Empty(diagnostics);
        var generatedSource = Assert.Single(generatedSources);
        Assert.Contains("__query.Read<global::Position>();", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__query.Write<global::Cell>();", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__query.Changed<global::Position>();", generatedSource, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[Singleton]")]
    [InlineData("[DontFragment]")]
    [InlineData("[Relationship]")]
    public void AskingForTheChangesOfAComponentThatIsntInTheTablesIsAnError(string attribute)
    {
        var (diagnostics, _) = Compile(
            $$"""
              internal record struct Health(int Points);

              {{attribute}}
              internal record struct Wind(float Speed);

              [Changed<Wind>]
              internal partial struct HealSystem : ISystem
              {
                  public void Execute(ref Health health)
                  {
                  }
              }
              """);

        var diagnostic = Assert.Single(diagnostics, x => x.Id == "BLDNA0024");
        Assert.Contains("[Changed<Wind>]", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void ASystemThatIsntPartialIsAnError()
    {
        var (diagnostics, _) = Compile(
            """
            internal record struct Health(int Points);

            internal struct HealSystem : ISystem
            {
                public void Execute(ref Health health)
                {
                }
            }
            """);

        Assert.Contains(diagnostics, x => x.Id == "BLDNA0016");
    }

    [Theory]
    [InlineData("public void Run(ref Health health) { }")]
    [InlineData("public int Execute(ref Health health) => 0;")]
    [InlineData("public void Execute(ref Health health) { } public void Execute(in Health health, int other) { }")]
    public void ASystemWithoutOneExecuteIsAnError(string members)
    {
        var (diagnostics, _) = Compile(
            $$"""
              internal record struct Health(int Points);

              internal partial struct HealSystem : ISystem
              {
                  {{members}}
              }
              """);

        Assert.Contains(diagnostics, x => x.Id == "BLDNA0017");
    }

    [Theory]
    [InlineData("out Health health", "out parameters")]
    [InlineData("in Named named", "a component is a struct that holds no references")]
    [InlineData("ref Parent parent", "WorldChanges.SetParent")]
    [InlineData("in Likes likes", "it's a relationship")]
    [InlineData("ref Entity entity", "take Entity without ref")]
    public void AnUnsupportedParameterIsAnError(string parameter, string reason)
    {
        var (diagnostics, _) = Compile(
            $$"""
              internal record struct Health(int Points);
              internal record struct Named(string Name);

              [Relationship]
              internal struct Likes;

              internal partial struct HealSystem : ISystem
              {
                  public void Execute({{parameter}})
                  {
                      {{(parameter.StartsWith("out", StringComparison.Ordinal) ? "health = default;" : string.Empty)}}
                  }
              }
              """);

        var diagnostic = Assert.Single(diagnostics, x => x.Id == "BLDNA0018");
        Assert.Contains(reason, diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private static (ImmutableArray<Diagnostic> Diagnostics, ImmutableArray<string> GeneratedSources) Compile(string source)
    {
        const string usings = """
                              using System.Numerics;
                              using bottlenoselabs.DnaEngine;

                              """;
        var compilation = CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText(usings + source, new CSharpParseOptions(LanguageVersion.Latest), "Snippet.cs", cancellationToken: TestContext.Current.CancellationToken)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
                .WithSpecificDiagnosticOptions([new KeyValuePair<string, ReportDiagnostic>("CS0649", ReportDiagnostic.Suppress)]));

        var driver = CSharpGeneratorDriver.Create(new SystemGenerator(), new JobGenerator())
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
