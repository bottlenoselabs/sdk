// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using bottlenoselabs.DnaEngine.SourceGenerators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class TextsGeneratorTests
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(x => MetadataReference.CreateFromFile(x)),
        MetadataReference.CreateFromFile(typeof(Translations).Assembly.Location)
    ];

    [Fact]
    public void TextsBecomePropertiesAndMethods()
    {
        var (diagnostics, source) = Generate(
            "Game.Ui",
            ("settings", """{ "firstLanguage": "en" }"""),
            ("en", """
                   {
                     "title": "Outpost",
                     "lives": "{player} has {count, plural, one {# life} other {# lives}}",
                     "menu.start-game": "Start",
                     "menu.options.sound_volume": "Volume: {volume, number}",
                     "whose": "{gender, select, female {her} other {their}} {class}"
                   }
                   """),
            ("fr", """{ "title": "{oops" }"""),
            ("notes", """{ "this": "is ignored" }"""));

        Assert.Empty(diagnostics);
        Assert.Contains("namespace Game.Ui;", source, StringComparison.Ordinal);
        Assert.Contains("internal static partial class Texts", source, StringComparison.Ordinal);
        Assert.Contains(
            "public static global::System.ReadOnlySpan<char> Title => global::bottlenoselabs.DnaEngine.Application.Current.Translations.Get(\"title\");",
            source,
            StringComparison.Ordinal);
        Assert.Contains("public static global::System.ReadOnlySpan<char> Lives(global::System.ReadOnlySpan<char> player, long count)", source, StringComparison.Ordinal);
        Assert.Contains(".Format(\"lives\", new Lives_Values(player, count));", source, StringComparison.Ordinal);
        Assert.Contains("public static partial class Menu", source, StringComparison.Ordinal);
        Assert.Contains("Translations.Get(\"menu.start-game\")", source, StringComparison.Ordinal);
        Assert.Contains("public static partial class Options", source, StringComparison.Ordinal);
        Assert.Contains("SoundVolume(long volume)", source, StringComparison.Ordinal);
        Assert.Contains("Whose(global::System.ReadOnlySpan<char> gender, global::System.ReadOnlySpan<char> @class)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void OneLanguageNeedsNoSettings()
    {
        var (diagnostics, source) = Generate(null, ("de", """{ "title": "Außenposten" }"""));

        Assert.Empty(diagnostics);
        Assert.DoesNotContain("namespace", source, StringComparison.Ordinal);
        Assert.Contains("Get(\"title\")", source, StringComparison.Ordinal);
    }

    [Fact]
    public void NoTextsMakeNoCode()
    {
        var model = TextsGenerator.CreateModel([], "Game");

        Assert.Null(model);
    }

    [Fact]
    public void TwoLanguagesNeedTheFirstOneNamed()
    {
        var (diagnostics, _) = Generate(null, ("en", "{}"), ("fr", "{}"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("BLDNA0020", diagnostic.Id);
        Assert.Contains("\"firstLanguage\": \"en\"", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void JsonMistakesAreWhereTheyAre()
    {
        var (diagnostics, _) = Generate(null, ("en", "{\n  \"title\": Outpost\n}"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("BLDNA0019", diagnostic.Id);
        var position = diagnostic.Location.GetLineSpan();
        Assert.EndsWith("en.json", position.Path, StringComparison.Ordinal);
        Assert.Equal(new LinePosition(1, 11), position.StartLinePosition);
    }

    [Fact]
    public void TextMistakesAreErrors()
    {
        var (diagnostics, source) = Generate(null, ("en", "{\n  \"ok\": \"Fine\",\n  \"lives\": \"{count, plural, one {# life}}\"\n}"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("BLDNA0021", diagnostic.Id);
        Assert.Equal(2, diagnostic.Location.GetLineSpan().StartLinePosition.Line);
        Assert.Contains("no case other", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains(" Ok =>", source, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1st", "starts with a letter")]
    [InlineData("menu..start", "between dots")]
    [InlineData("menu start", "has ' '")]
    [InlineData("texts", "same name as the class")]
    [InlineData("menu.menu", "same name as the class")]
    public void NamesThatCantBeInCodeAreErrors(string name, string explanation)
    {
        var (diagnostics, _) = Generate(null, ("en", $$"""{ "{{name}}": "Text" }"""));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("BLDNA0022", diagnostic.Id);
        Assert.Contains(explanation, diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("start_game", "start-game")]
    [InlineData("menu", "menu.start")]
    [InlineData("menu.start", "menu")]
    public void TextsThatNeedOneNameAreErrors(string first, string second)
    {
        var (diagnostics, _) = Generate(null, ("en", $$"""{ "{{first}}": "One", "{{second}}": "Two" }"""));

        Assert.Equal("BLDNA0023", Assert.Single(diagnostics).Id);
    }

    private static (ImmutableArray<Diagnostic> Diagnostics, string Source) Generate(
        string? rootNamespace,
        params (string Name, string Json)[] files)
    {
        var compilation = CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText("internal static class Program { }", new CSharpParseOptions(LanguageVersion.Latest), "Snippet.cs", cancellationToken: TestContext.Current.CancellationToken)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var texts = files.Select(x => (AdditionalText)new Text(Path.Combine("Assets", "Raw", "Texts", x.Name + ".json"), x.Json)).ToImmutableArray();
        var options = new OptionsProvider(texts.Where(x => !x.Path.EndsWith("notes.json", StringComparison.Ordinal)), rootNamespace);

        var driver = CSharpGeneratorDriver.Create([new TextsGenerator().AsSourceGenerator()], texts, new CSharpParseOptions(LanguageVersion.Latest), options)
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

    private sealed class Text(string path, string text) : AdditionalText
    {
        public override string Path { get; } = path;

        public override SourceText GetText(CancellationToken cancellationToken = default)
        {
            return SourceText.From(text);
        }
    }

    private sealed class OptionsProvider(IEnumerable<AdditionalText> texts, string? rootNamespace) : AnalyzerConfigOptionsProvider
    {
        private readonly HashSet<string> _paths = [.. texts.Select(x => x.Path)];

        public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(
            rootNamespace == null ? [] : new Dictionary<string, string> { ["build_property.RootNamespace"] = rootNamespace });

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
        {
            return new Options([]);
        }

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
        {
            return new Options(_paths.Contains(textFile.Path) ? new Dictionary<string, string> { [TextsGenerator.TextsMetadata] = "true" } : []);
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
