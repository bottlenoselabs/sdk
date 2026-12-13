// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.Sdk.Game.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class MemoryCallSiteGeneratorTests
{
    private const string Snippet = """
        using bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;
        using bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Diagnostics;

        namespace Game;

        internal static class Program
        {
            public static void Run(MemoryHeap heap, MemoryCallSite callSite)
            {
                var block = heap.Allocate(16);
                var numbers = heap.Allocate<long>(4);
                heap.Free(numbers, callSite);
                heap.Free(block);
            }
        }
        """;

    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(x => MetadataReference.CreateFromFile(x)),
        MetadataReference.CreateFromFile(typeof(MemoryHeap).Assembly.Location)
    ];

    [Fact]
    public void CallsThatLeaveOutTheirCallSiteAreGivenOne()
    {
        var (diagnostics, source) = Generate(isEnabledChecks: true);

        Assert.Empty(diagnostics);
        Assert.Equal(3, source.Split("[global::System.Runtime.CompilerServices.InterceptsLocationAttribute(").Length - 1);
        Assert.Contains("\"Systems/Game.cs\"u8, 10)", source, StringComparison.Ordinal);
        Assert.Contains("\"Systems/Game.cs\"u8, 11)", source, StringComparison.Ordinal);
        Assert.Contains("\"Systems/Game.cs\"u8, 13)", source, StringComparison.Ordinal);
        Assert.DoesNotContain("/project", source, StringComparison.Ordinal);
    }

    [Fact]
    public void NothingIsGeneratedWithoutChecks()
    {
        var (diagnostics, source) = Generate(isEnabledChecks: false);

        Assert.Empty(diagnostics);
        Assert.Equal(string.Empty, source);
    }

    private static (ImmutableArray<Diagnostic> Diagnostics, string Source) Generate(bool isEnabledChecks)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest)
            .WithFeatures([new KeyValuePair<string, string>("InterceptorsNamespaces", MemoryCallSiteGenerator.GeneratedNamespace)]);
        var compilation = CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText(Snippet, parseOptions, "/project/Systems/Game.cs", cancellationToken: TestContext.Current.CancellationToken)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var options = new OptionsProvider(new Dictionary<string, string>
        {
            ["build_property.IsEnabledChecks"] = isEnabledChecks ? "true" : "false",
            ["build_property.ProjectDir"] = "/project/"
        });

        var driver = CSharpGeneratorDriver.Create([new MemoryCallSiteGenerator().AsSourceGenerator()], [], parseOptions, options)
            .RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics, TestContext.Current.CancellationToken);

        var diagnostics = generatorDiagnostics
            .Concat(outputCompilation.GetDiagnostics(TestContext.Current.CancellationToken))
            .Where(x => x.Severity >= DiagnosticSeverity.Warning)
            .ToImmutableArray();
        var source = driver.GetRunResult().GeneratedTrees
            .Select(x => x.GetText(TestContext.Current.CancellationToken).ToString())
            .SingleOrDefault() ?? string.Empty;
        return (diagnostics, source);
    }

    private sealed class OptionsProvider(Dictionary<string, string> values) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(values);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
        {
            return new Options([]);
        }

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
        {
            return new Options([]);
        }
    }

    private sealed class Options(Dictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
        {
            return values.TryGetValue(key, out value);
        }
    }
}
