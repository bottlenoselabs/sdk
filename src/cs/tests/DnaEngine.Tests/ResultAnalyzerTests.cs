// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using bottlenoselabs.DnaEngine.SourceGenerators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class ResultAnalyzerTests
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(x => MetadataReference.CreateFromFile(x)),
        MetadataReference.CreateFromFile(typeof(Result).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(CommandResult).Assembly.Location)
    ];

    [Fact]
    public void AResultThatIsntReadIsAWarning()
    {
        var diagnostics = Analyze(
            """
            internal sealed class Game
            {
                public Result Save() => Result.Success;

                public Result<int> CountSaves() => 2;

                public CommandResult Greet() => "Hello.";

                public void Update(Game? other)
                {
                    Save();
                    CountSaves();
                    Greet();
                    other?.Save();
                }
            }
            """);

        Assert.All(diagnostics, diagnostic => Assert.Equal("BLDNA0015", diagnostic.Id));
        Assert.Equal(
            [
                "'Save' returns a result that isn't read: check IsError, or write _ = to ignore it",
                "'CountSaves' returns a result that isn't read: check IsError, or write _ = to ignore it",
                "'Greet' returns a result that isn't read: check IsError, or write _ = to ignore it",
                "'Save' returns a result that isn't read: check IsError, or write _ = to ignore it"
            ],
            diagnostics.Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void AResultThatIsReadOrDiscardedIsNot()
    {
        var diagnostics = Analyze(
            """
            internal sealed class Game
            {
                public Result Save() => Result.Success;

                public Result<int> CountSaves() => 2;

                public int Score() => 1;

                public Result Update()
                {
                    _ = Save();
                    var count = CountSaves();
                    if (Save().IsError)
                    {
                        return Save();
                    }

                    Score();
                    _ = CountSaves().TryGetValue(out var saves);
                    return count.IsError ? count.Error : Result.Success;
                }
            }
            """);

        Assert.Empty(diagnostics);
    }

    private static ImmutableArray<Diagnostic> Analyze(string source)
    {
        const string usings = """
                              using bottlenoselabs.DnaEngine;
                              using bottlenoselabs.Sdk.Game.Dna.Framework.Results;

                              """;
        var compilation = CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText(usings + source, new CSharpParseOptions(LanguageVersion.Latest), "Snippet.cs", cancellationToken: TestContext.Current.CancellationToken)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        Assert.Empty(compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(x => x.Severity >= DiagnosticSeverity.Warning));

        var analyzed = compilation.WithAnalyzers([new ResultAnalyzer()], new AnalyzerOptions([]));
        return analyzed.GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken).GetAwaiter().GetResult()
            .OrderBy(x => x.Location.SourceSpan.Start)
            .ToImmutableArray();
    }
}
