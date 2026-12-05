// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.DnaEngine.SourceGenerators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     Snippets compiled with <see cref="GpuVertexGenerator" />: its compile errors, and code that compiles.
/// </summary>
public sealed class GpuVertexGeneratorTests
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(x => MetadataReference.CreateFromFile(x)),
        MetadataReference.CreateFromFile(typeof(GpuVertexAttribute).Assembly.Location)
    ];

    [Fact]
    public void VertexTypeCompiles()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            namespace Game.Rendering;

            [GpuVertex]
            internal readonly partial struct Vertex
            {
                public readonly Vector3 Position;
                public readonly Rgba8U Color;
            }
            """);

        Assert.Empty(diagnostics);
        var generatedSource = Assert.Single(generatedSources);
        Assert.Contains("namespace Game.Rendering;", generatedSource, StringComparison.Ordinal);
        Assert.Contains("partial struct Vertex : global::bottlenoselabs.DnaEngine.IGpuVertex", generatedSource, StringComparison.Ordinal);
    }

    [Fact]
    public void VertexTypeInTheGlobalNamespaceNestedInAGenericTypeCompiles()
    {
        var (diagnostics, generatedSources) = Compile(
            """
            internal partial class Mesh<T>
            {
                [GpuVertex]
                internal partial record struct Vertex
                {
                    public Vector3 @event;
                }
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Single(generatedSources);
    }

    [Fact]
    public void VertexTypeNotPartialIsAnError()
    {
        AssertError("BLDNA0001", "[GpuVertex] internal struct Vertex { public Vector3 Position; }");
    }

    [Fact]
    public void VertexTypeInANonPartialTypeIsAnError()
    {
        AssertError("BLDNA0001", "internal class Mesh { [GpuVertex] internal partial struct Vertex { public Vector3 Position; } }");
    }

    [Fact]
    public void FieldOfAnUnsupportedTypeIsAnError()
    {
        AssertError("BLDNA0002", "[GpuVertex] internal partial struct Vertex { public Vector3 Position; public double Weight; }");
    }

    [Fact]
    public void AutoPropertyIsAnError()
    {
        AssertError("BLDNA0003", "[GpuVertex] internal partial struct Vertex { public Vector3 Position { get; set; } }");
    }

    [Fact]
    public void PositionalRecordStructIsAnError()
    {
        AssertError("BLDNA0003", "[GpuVertex] internal partial record struct Vertex(Vector3 Position);");
    }

    [Fact]
    public void VertexTypeWithNoFieldsIsAnError()
    {
        AssertError("BLDNA0004", "[GpuVertex] internal partial struct Vertex { public static Vector3 Origin; }");
    }

    [Fact]
    public void GenericVertexTypeIsAnError()
    {
        AssertError("BLDNA0005", "[GpuVertex] internal partial struct Vertex<T> { public Vector3 Position; }");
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

    /// <summary>
    ///     Compiles <paramref name="source" /> with the generator.
    /// </summary>
    /// <returns>The errors and warnings, the generator's and the compiler's, and the generated sources.</returns>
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
                // Snippets only declare vertex types, so their fields are never assigned
                .WithSpecificDiagnosticOptions([new KeyValuePair<string, ReportDiagnostic>("CS0649", ReportDiagnostic.Suppress)]));

        var driver = CSharpGeneratorDriver.Create(new GpuVertexGenerator())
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
