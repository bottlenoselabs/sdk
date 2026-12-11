// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard.Tests;

public sealed class TextsCookerTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("assetyard-tests-");

    public void Dispose()
    {
        _folder.Delete(recursive: true);
    }

    [Fact]
    public void CooksEachLanguageAndTheListOfThem()
    {
        WriteTexts("settings", """{ "firstLanguage": "en" }""");
        WriteTexts("en", """{ "title": "Outpost", "lives": "{count, plural, one {# life} other {# lives}}" }""");
        WriteTexts("fr", """{ "title": "Avant-poste", "lives": "{count, plural, one {# vie} other {# vies}}" }""");
        WriteTexts("pt-br", """{ "title": "Posto avançado" }""");
        var project = Project();

        Assert.Equal((4, 0), Cook(project));
        var languages = ReadLanguages();
        Assert.Equal("en", languages.FirstLanguage);
        Assert.Equal(["en", "fr", "pt-BR"], languages.Languages);
        var french = ReadTexts("fr");
        Assert.Equal("fr", french.Language);
        Assert.Equal(["title", "lives"], french.Texts.Select(x => x.Id));
        Assert.Equal("Avant-poste", french.Texts[0].Message.Literal);
        var plural = Assert.IsType<TextMessage.PluralPart>(Assert.Single(french.Texts[1].Message.Parts));
        Assert.Equal(0, plural.Value);
        Assert.Equal([PluralCategory.One, PluralCategory.Other], plural.Categories.Select(x => x.Category));
        Assert.Equal(PluralCategory.One, french.Cardinals.Select(0));
        Assert.Equal(PluralCategory.Other, ReadTexts("en").Cardinals.Select(0));
        Assert.Equal(PluralCategory.Few, ReadTexts("en").Ordinals.Select(3));
        Assert.Equal("1 life", Format(ReadTexts("pt-BR").Texts[1].Message));
        Assert.Equal((0, 0), Cook(project));
    }

    [Fact]
    public void OneLanguageNeedsNoSettings()
    {
        WriteTexts("de", """{ "title": "Außenposten" }""");

        var compiled = TextsCooker.Compile(Project(), out _);

        Assert.Null(compiled.Error);
        Assert.Equal("de", compiled.Languages!.FirstLanguage);
        Assert.Empty(Assert.Single(compiled.Texts).Warnings);
    }

    [Theory]
    [InlineData("""{ "firstLanguage": "fr" }""", "has no file")]
    [InlineData("""{ "firstLanguage": "en", "fallback": "en" }""", "isn't a setting")]
    [InlineData(null, "Say which language")]
    public void FirstLanguageIsKnown(string? settings, string explanation)
    {
        WriteTexts("en", """{ "title": "Outpost" }""");
        WriteTexts("es", """{ "title": "Puesto" }""");
        if (settings != null)
        {
            WriteTexts("settings", settings);
        }

        Assert.Equal((0, 1), Cook(Project()));
        Assert.Contains(explanation, TextsCooker.Compile(Project(), out _).Error, StringComparison.Ordinal);
    }

    [Fact]
    public void FilesAreNamedAfterLanguages()
    {
        WriteTexts("english", """{ "title": "Outpost" }""");

        var compiled = TextsCooker.Compile(Project(), out _);

        Assert.Contains("isn't named after a language", compiled.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void TranslationsThatCantBeShownShowInTheFirstLanguage()
    {
        WriteTexts("settings", """{ "firstLanguage": "en" }""");
        WriteTexts(
            "en",
            """
            {
              "greeting": "Hello, {player}",
              "lives": "{count, plural, one {# life} other {# lives}}",
              "missing": "Missing",
              "broken": "Fine"
            }
            """);
        WriteTexts(
            "fr",
            """
            {
              "greeting": "Bonjour, {palyer}",
              "lives": "{count, select, other {vies}}",
              "broken": "{oops",
              "extra": "En trop"
            }
            """);

        var compiled = TextsCooker.Compile(Project(), out _);

        var french = compiled.Texts.Single(x => x.File.Language == "fr");
        Assert.Equal(["Hello, ?", "1 life", "Missing", "Fine"], french.File.Texts.Select(x => Format(x.Message)));
        var warnings = string.Join("\n", french.Warnings);
        Assert.Contains("{palyer}, which isn't a value of the text in en: its values are {player}", warnings, StringComparison.Ordinal);
        Assert.Contains("uses {count} as a choice of words, and in en it's a number", warnings, StringComparison.Ordinal);
        Assert.Contains("fr.json:4: \"broken\"", warnings, StringComparison.Ordinal);
        Assert.Contains("no translation of \"missing\"", warnings, StringComparison.Ordinal);
        Assert.Contains("\"extra\", which en doesn't have", warnings, StringComparison.Ordinal);
    }

    [Fact]
    public void PluralsHaveTheFormsOfTheirLanguage()
    {
        WriteTexts("settings", """{ "firstLanguage": "en" }""");
        WriteTexts(
            "en",
            """
            {
              "lives": "{count, plural, one {# life} other {# lives}}",
              "exact": "{count, plural, =1 {a life} other {# lives}}",
              "few": "{count, plural, one {# life} few {# lives} other {# lives}}"
            }
            """);
        WriteTexts(
            "pl",
            """
            {
              "lives": "{count, plural, one {# życie} other {# żyć}}",
              "exact": "{count, plural, one {# życie} few {# życia} many {# żyć} other {# życia}}",
              "few": "{count, plural, one {# życie} few {# życia} many {# żyć} other {# życia}}"
            }
            """);

        var compiled = TextsCooker.Compile(Project(), out _);

        var english = compiled.Texts.Single(x => x.File.Language == "en").Warnings;
        Assert.Equal("en.json:4: \"few\": few never applies in en, whose plurals are one, other.", Assert.Single(english));
        var polish = compiled.Texts.Single(x => x.File.Language == "pl").Warnings;
        Assert.Equal(
            "pl.json:2: \"lives\": {count, ...} has no case few, many, which pl has for its plurals, so other shows in its place.",
            Assert.Single(polish));
    }

    [Fact]
    public void TextsThatAreGoneAreDeleted()
    {
        WriteTexts("settings", """{ "firstLanguage": "en" }""");
        WriteTexts("en", """{ "title": "Outpost" }""");
        WriteTexts("fr", """{ "title": "Avant-poste" }""");
        var project = Project();
        _ = TextsCooker.Cook(project);

        File.Delete(RawTexts("fr"));
        Assert.Equal((2, 0), Cook(project));
        Assert.False(File.Exists(CookedTexts("fr")));
        Assert.Equal(["en"], ReadLanguages().Languages);

        Directory.Delete(Path.GetDirectoryName(RawTexts("en"))!, recursive: true);
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "Assets", "Raw"));
        Assert.Equal((2, 0), Cook(project));
        Assert.Empty(Directory.EnumerateFiles(Path.GetDirectoryName(CookedTexts("en"))!));
    }

    [Fact]
    public void FontsGetTheCharactersOfTheTexts()
    {
        WriteTexts("settings", """{ "firstLanguage": "en" }""");
        WriteTexts("en", """{ "score": "Score: {score, number}", "broken": "{x" }""");
        WriteTexts("ja", """{ "score": "スコア：{score, number}" }""");
        var project = Project();

        var all = TextsCooker.ReadCharacters(project, null);
        var japanese = TextsCooker.ReadCharacters(project, ["ja"]);

        Assert.Equal(["en", "ja"], all['7']);
        Assert.Equal(["ja"], all['ス']);
        Assert.Equal(["en"], all['S']);
        Assert.Equal(["en"], all['{']);
        Assert.DoesNotContain((int)'S', japanese.Keys);
        Assert.Contains((int)'ア', japanese.Keys);
        Assert.Empty(TextsCooker.ReadCharacters(project, []));
    }

    [Fact]
    public void ChangedCharactersAreTold()
    {
        WriteTexts("settings", """{ "firstLanguage": "en" }""");
        WriteTexts("en", """{ "title": "Outpost" }""");
        WriteTexts("fr", """{ "title": "Avant-poste" }""");
        var project = Project();
        _ = TextsCooker.Compile(project, out var first);

        WriteTexts("fr", """{ "title": "Poste avancé" }""");
        _ = TextsCooker.Compile(project, out var changed);
        WriteTexts("fr", """{ "title": "Poste avancé!" }""");
        WriteTexts("en", """{ "title": "Outpost!" }""");
        _ = TextsCooker.Compile(project, out var both);
        WriteTexts("en", """{ "title": "Outpost?!" }""");
        _ = TextsCooker.Compile(project, out var english);
        WriteTexts("en", """{ "title": "?!Outpost" }""");
        _ = TextsCooker.Compile(project, out var none);

        Assert.Empty(first);
        Assert.Equal(["fr"], changed);
        Assert.Equal(["en", "fr"], both);
        Assert.Equal(["en"], english);
        Assert.Empty(none);
    }

    private static (int Cooked, int Failed) Cook(AssetProject project)
    {
        var (cooked, failed, _) = TextsCooker.Cook(project);
        return (cooked, failed);
    }

    private static string Format(TextMessage message)
    {
        var text = new System.Text.StringBuilder();
        foreach (var part in message.Parts)
        {
            switch (part)
            {
                case TextMessage.LiteralPart literal:
                    text.Append(literal.Text);
                    break;
                case TextMessage.PluralPart plural:
                    text.Append(Format(plural.Find(1, PluralCategory.One)).Replace("#", "1", StringComparison.Ordinal));
                    break;
                case TextMessage.PoundPart:
                    text.Append('#');
                    break;
                default:
                    text.Append('?');
                    break;
            }
        }

        return text.ToString();
    }

    private AssetProject Project()
    {
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "Assets", "Raw"));
        return Assert.Single(AssetProject.FindAll(_folder.FullName));
    }

    private string RawTexts(string language)
    {
        return Path.Combine(_folder.FullName, "Assets", "Raw", "Texts", language + ".json");
    }

    private string CookedTexts(string language)
    {
        return Path.Combine(_folder.FullName, "Assets", "Cooked", "Texts", language + ".texts");
    }

    private void WriteTexts(string name, string json)
    {
        var path = RawTexts(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }

    private TextsFile ReadTexts(string language)
    {
        Assert.True(TextsFile.TryRead(File.ReadAllBytes(CookedTexts(language)), out var file, out var error), error);
        return file;
    }

    private LanguagesFile ReadLanguages()
    {
        var path = Path.Combine(_folder.FullName, "Assets", "Cooked", LanguagesFile.Path);
        Assert.True(LanguagesFile.TryRead(File.ReadAllBytes(path), out var file, out var error), error);
        return file;
    }
}
