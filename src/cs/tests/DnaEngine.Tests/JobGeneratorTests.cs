// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.DnaEngine.SourceGenerators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class JobGeneratorTests
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(x => MetadataReference.CreateFromFile(x)),
        MetadataReference.CreateFromFile(typeof(IJob).Assembly.Location)
    ];

    [Fact]
    public void JobListsTheDataThatItWritesAndReads()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            namespace Game.Particles;

            internal partial struct MoveJob : IJobForEach
            {
                public JobData<Vector3> Positions;
                public ReadOnlyJobData<Vector3> Velocities;
                public JobList<int> Fast;
                public float DeltaTime;

                public void Execute(int index)
                {
                    Positions[index] += Velocities[index] * DeltaTime;
                }
            }
            """);

        Assert.Empty(diagnostics);
        var generatedSource = Assert.Single(generatedSources);
        Assert.Contains("namespace Game.Particles;", generatedSource, StringComparison.Ordinal);
        Assert.Contains(
            "void global::bottlenoselabs.DnaEngine.IJobForEach.ListJobData(ref global::bottlenoselabs.DnaEngine.JobDataList __list)",
            generatedSource,
            StringComparison.Ordinal);
        Assert.Contains("__list.Write(this.Positions);", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__list.Write(this.Fast);", generatedSource, StringComparison.Ordinal);
        Assert.Contains("__list.Read(this.Velocities);", generatedSource, StringComparison.Ordinal);
        Assert.DoesNotContain("DeltaTime", generatedSource, StringComparison.Ordinal);
    }

    [Fact]
    public void JobsOfEachKindOfStructCompile()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            internal partial class Loader<T>
            {
                internal readonly partial struct DecodeJob : IJob
                {
                    public readonly ReadOnlyJobData<byte> File;
                    public readonly JobData<byte>? Pixels;

                    public void Execute() { }
                }

                internal partial record struct CopyJob(ReadOnlyJobData<int> From, JobData<int> To) : IJob
                {
                    public JobData<int>? Log { get; init; }

                    public void Execute() { }
                }

                internal partial struct SumJob<TItem> : IJob, IJobForEach
                    where TItem : unmanaged
                {
                    public ReadOnlyJobData<TItem> @event;
                    public static JobData<TItem>? Shared;

                    public void Execute() { }

                    public void Execute(int index) { }
                }
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Equal(3, generatedSources.Length);
        Assert.Contains(generatedSources, x => x.Contains("readonly partial struct DecodeJob", StringComparison.Ordinal));
        Assert.Contains(generatedSources, x => x.Contains("__list.Write(this.Log);", StringComparison.Ordinal));
        var sumJob = Assert.Single(generatedSources, x => x.Contains("SumJob<TItem>", StringComparison.Ordinal));
        Assert.Contains("IJob.ListJobData", sumJob, StringComparison.Ordinal);
        Assert.Contains("IJobForEach.ListJobData", sumJob, StringComparison.Ordinal);
        Assert.Contains("__list.Read(this.@event);", sumJob, StringComparison.Ordinal);
        Assert.DoesNotContain("Shared", sumJob, StringComparison.Ordinal);
    }

    [Fact]
    public void JobWithAResultListsTheDataThatItReads()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            namespace Game.Loading;

            internal partial struct ReadJob : IJob<string?>
            {
                public ReadOnlyJobData<byte> File;

                public string? Execute()
                {
                    return File.Length > 0 ? "model" : null;
                }
            }

            internal partial struct MeasureJob : IJob<(int Width, int Height)>
            {
                public (int Width, int Height) Execute()
                {
                    return (1, 2);
                }
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Equal(2, generatedSources.Length);
        var readJob = Assert.Single(generatedSources, x => x.Contains("ReadJob", StringComparison.Ordinal));
        Assert.Contains("void global::bottlenoselabs.DnaEngine.IJob<string?>.ListJobData(", readJob, StringComparison.Ordinal);
        Assert.Contains("__list.Read(this.File);", readJob, StringComparison.Ordinal);
    }

    [Fact]
    public void JobDeclaredInPartsGetsItsListOnce()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            internal partial struct SaveJob
            {
                public ReadOnlyJobData<byte> Bytes;
            }

            internal partial struct SaveJob : IJob
            {
                public void Execute() { }
            }

            internal partial struct SaveJob : System.IEquatable<SaveJob>
            {
                public bool Equals(SaveJob other) => true;
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Contains("__list.Read(this.Bytes);", Assert.Single(generatedSources), StringComparison.Ordinal);
    }

    [Fact]
    public void JobWithAListOfItsOwnGetsNone()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            internal struct SaveJob : IJob
            {
                public void Execute() { }

                void IJob.ListJobData(ref JobDataList list) { }
            }

            internal struct LoadJob : IJob
            {
                public void Execute() { }

                public void ListJobData(ref JobDataList list) { }
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Empty(generatedSources);
    }

    [Fact]
    public void StructThatIsntAJobGetsNone()
    {
        var (diagnostics, generatedSources) = Compile("internal partial struct Item : System.IEquatable<Item> { public bool Equals(Item other) => true; }");

        Assert.Empty(diagnostics);
        Assert.Empty(generatedSources);
    }

    [Fact]
    public void JobNotPartialIsAnError()
    {
        AssertError("BLDNA0014", "internal struct SaveJob : IJob { public void Execute() { } }");
    }

    [Fact]
    public void JobInATypeThatIsntPartialIsAnError()
    {
        AssertError("BLDNA0014", "internal class Saving { internal partial struct SaveJob : IJob { public void Execute() { } } }");
    }

    private static void AssertError(string id, string source)
    {
        var (diagnostics, generatedSources) = Compile(source);

        var diagnostic = Assert.Single(diagnostics, x => x.Id.StartsWith("BLDNA", StringComparison.Ordinal));
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.NotEqual(Location.None, diagnostic.Location);
        Assert.Empty(generatedSources);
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

        var driver = CSharpGeneratorDriver.Create(new JobGenerator())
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
