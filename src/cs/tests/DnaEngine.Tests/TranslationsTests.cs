// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class TranslationsTests : IDisposable
{
    private static readonly PluralRules English = new(
    [
        new PluralRule(PluralCategory.One, [[new PluralRelation(PluralOperand.I, 0, false, [new PluralRange(1, 1)]), new PluralRelation(PluralOperand.V, 0, false, [new PluralRange(0, 0)])]])
    ]);

    private static readonly PluralRules EnglishOrdinals = new(
    [
        new PluralRule(PluralCategory.One, [[Modulo(10, 1, 1), Modulo(100, 11, 11, isNegated: true)]]),
        new PluralRule(PluralCategory.Two, [[Modulo(10, 2, 2), Modulo(100, 12, 12, isNegated: true)]]),
        new PluralRule(PluralCategory.Few, [[Modulo(10, 3, 3), Modulo(100, 13, 13, isNegated: true)]])
    ]);

    private static readonly PluralRules French = new(
    [
        new PluralRule(PluralCategory.One, [[new PluralRelation(PluralOperand.I, 0, false, [new PluralRange(0, 1)])]])
    ]);

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("dnaengine-tests-");
    private readonly ApplicationOptions _options;
    private readonly Assets _assets;
    private IReadOnlyList<string> _playersLanguages = ["fr-CA", "en-US"];

    public TranslationsTests()
    {
        _options = new ApplicationOptions { AssetsDirectory = _folder.FullName, IsEnabledAssetHotReload = false };
        _assets = new Assets(NullLogger<Assets>.Instance, _options);
    }

    public void Dispose()
    {
        _assets.Dispose();
        _options.Dispose();
        _folder.Delete(recursive: true);
    }

    [Theory]
    [InlineData("pt-PT", "pt-BR")]
    [InlineData("PT-br", "pt-BR")]
    [InlineData("fr-CA", "fr")]
    [InlineData("zh-TW", "zh-Hant")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("zh", "zh-Hans")]
    [InlineData("ja-JP", "en")]
    public void ThePlayersLanguageIsTheClosestOne(string playersLanguage, string language)
    {
        string[] languages = ["en", "fr", "pt-BR", "zh-Hans", "zh-Hant"];

        Assert.Equal(language, Translations.PickLanguage(languages, [playersLanguage], "en"));
    }

    [Fact]
    public void ThePlayersFirstLanguageThatTheGameHasWins()
    {
        string[] languages = ["en", "fr", "de"];

        Assert.Equal("de", Translations.PickLanguage(languages, ["ja", "de-AT", "fr"], "en"));
        Assert.Equal("en", Translations.PickLanguage(languages, [], "en"));
    }

    [Fact]
    public void LoadsThePlayersLanguage()
    {
        WriteTexts();
        var translations = Create();

        translations.Load();

        Assert.Equal("fr", translations.Language);
        Assert.Equal("en", translations.FirstLanguage);
        Assert.Equal(["en", "fr"], translations.Languages);
        Assert.True(translations.IsPlayersLanguage);
        Assert.Equal("Avant-poste", translations.Get("title").ToString());
    }

    [Fact]
    public void FormatsValuesPluralsAndChoices()
    {
        WriteTexts();
        var translations = Create();
        translations.Load();
        _ = translations.SetLanguage("en");

        Assert.Equal("Ada has no lives", Format(translations, "lives", "Ada", 0));
        Assert.Equal("Ada has 1 life", Format(translations, "lives", "Ada", 1));
        Assert.Equal("Ada has 22 lives", Format(translations, "lives", "Ada", 22));
        Assert.Equal("Ada has -1 life", Format(translations, "lives", "Ada", -1));
        Assert.Equal("1st, 2nd, 3rd, 11th, 21st", string.Join(", ", new long[] { 1, 2, 3, 11, 21 }.Select(x => Format(translations, "place", string.Empty, x))));
        Assert.Equal("You and 2 others: her turn", Format(translations, "turn", "female", 3));
        Assert.Equal("You: their turn", Format(translations, "turn", "robot", 1));
        Assert.Equal("Score: 9223372036854775807", Format(translations, "score", string.Empty, long.MaxValue));
        Assert.Equal("Ada a 0 vie", Format(translations, "lives", "Ada", 0, "fr"));
        Assert.Equal("Ada a 2 vies", Format(translations, "lives", "Ada", 2, "fr"));
    }

    [Fact]
    public void TextWithValuesIsWrittenWithoutThem()
    {
        WriteTexts();
        var translations = Create();
        translations.Load();
        _ = translations.SetLanguage("en");

        Assert.Equal(" has no lives", translations.Get("lives").ToString());
    }

    [Fact]
    public void GameCanChooseTheLanguage()
    {
        WriteTexts();
        var translations = Create();
        translations.Load();
        var changes = 0;
        translations.Changed += (_, _) => changes++;

        var result = translations.SetLanguage("EN");
        var missing = translations.SetLanguage("de");
        _playersLanguages = ["fr"];
        translations.OnPlayersLanguagesChanged();

        Assert.False(result.IsError);
        Assert.True(missing.IsError);
        Assert.Equal(ErrorCode.NotFound, missing.Error.Code);
        Assert.Contains("only in en, fr", missing.Error.Message, StringComparison.Ordinal);
        Assert.Equal("en", translations.Language);
        Assert.False(translations.IsPlayersLanguage);
        Assert.Equal(1, changes);

        Assert.False(translations.UsePlayersLanguage().IsError);
        Assert.Equal("fr", translations.Language);
        Assert.True(translations.IsPlayersLanguage);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void FollowsThePlayersLanguageWhenItChanges()
    {
        WriteTexts();
        var translations = Create();
        translations.Load();

        _playersLanguages = ["en-GB"];
        translations.OnPlayersLanguagesChanged();

        Assert.Equal("en", translations.Language);
    }

    [Fact]
    public void MissingTextsShowTheirNames()
    {
        var translations = Create();
        translations.Load();

        Assert.Empty(translations.Languages);
        Assert.Equal(string.Empty, translations.Language);
        Assert.Equal("title", translations.Get("title").ToString());
        Assert.True(translations.SetLanguage("en").IsError);

        WriteTexts();
        translations.Load();
        Assert.Equal("nope", translations.Get("nope").ToString());
    }

    [Fact]
    public void DamagedTextsAreAnError()
    {
        WriteTexts();
        File.WriteAllBytes(Path.Combine(_folder.FullName, "Texts", "en.texts"), "TEXT\u0001"u8.ToArray());
        var translations = Create();
        translations.Load();

        var result = translations.SetLanguage("en");

        Assert.Equal(ErrorCode.FileDamaged, result.Error.Code);
        Assert.Equal("fr", translations.Language);
    }

    [Fact]
    public void CookedAgainTextsAreReloaded()
    {
        WriteTexts();
        var translations = Create();
        translations.Load();
        var changes = 0;
        translations.Changed += (_, _) => changes++;

        WriteTexts(frenchTitle: "Poste avancé");
        _assets.RaiseChanged("Texts/en.texts");
        _assets.RaiseChanged("Texts/fr.texts");

        Assert.Equal("Poste avancé", translations.Get("title").ToString());
        Assert.Equal(1, changes);
    }

    [Fact]
    public void TextsOfAFrameStayWhileMoreAreWritten()
    {
        WriteTexts();
        var translations = Create();
        translations.Load();
        _ = translations.SetLanguage("en");
        var name = new string('x', 3000);

        var first = translations.Format("lives", new Values("Ada", 1));
        var long1 = translations.Format("lives", new Values(name, 2));
        var long2 = translations.Format("lives", new Values(long1, 3));

        Assert.Equal("Ada has 1 life", first.ToString());
        Assert.Equal($"{name} has 2 lives", long1.ToString());
        Assert.Equal($"{name} has 2 lives has 3 lives", long2.ToString());
    }

    [Fact]
    public void WritingTextsMakesNoGarbage()
    {
        WriteTexts();
        var translations = Create();
        translations.Load();
        _ = translations.SetLanguage("en");
        for (var i = 0; i < 3; i++)
        {
            WriteFrame(translations);
            translations.BeginFrame();
        }

        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            WriteFrame(translations);
            translations.BeginFrame();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - start);

        static void WriteFrame(Translations translations)
        {
            _ = translations.Get("title");
            _ = translations.Format("lives", new Values("Ada", 7));
            _ = translations.Format("place", new Values("Ada", 23));
            _ = translations.Format("turn", new Values("female", 1_000_000));
        }
    }

    private static PluralRelation Modulo(
        long modulus,
        long first,
        long last,
        bool isNegated = false)
    {
        return new PluralRelation(PluralOperand.N, modulus, isNegated, [new PluralRange(first, last)]);
    }

    private static string Format(
        Translations translations,
        string id,
        string text,
        long number,
        string? language = null)
    {
        if (language != null)
        {
            _ = translations.SetLanguage(language);
        }

        return translations.Format(id, new Values(text, number)).ToString();
    }

    private static TextMessage Message(params TextMessage.Part[] parts)
    {
        return new TextMessage(parts);
    }

    private static TextMessage.LiteralPart Literal(string text)
    {
        return new TextMessage.LiteralPart(text);
    }

    private Translations Create()
    {
        return new Translations(NullLogger<Translations>.Instance, _assets, () => _playersLanguages);
    }

    private void WriteTexts(string frenchTitle = "Avant-poste")
    {
        var lives = Message(
            new TextMessage.TextPart(0),
            Literal(" has "),
            new TextMessage.PluralPart(
                1,
                IsOrdinal: false,
                Offset: 0,
                [new TextMessage.PluralNumberCase(0, Message(Literal("no lives")))],
                [
                    new TextMessage.PluralCategoryCase(PluralCategory.One, Message(new TextMessage.PoundPart(), Literal(" life"))),
                    new TextMessage.PluralCategoryCase(PluralCategory.Other, Message(new TextMessage.PoundPart(), Literal(" lives")))
                ]));
        var place = Message(new TextMessage.PluralPart(
            1,
            IsOrdinal: true,
            Offset: 0,
            [],
            [
                new TextMessage.PluralCategoryCase(PluralCategory.One, Message(new TextMessage.PoundPart(), Literal("st"))),
                new TextMessage.PluralCategoryCase(PluralCategory.Two, Message(new TextMessage.PoundPart(), Literal("nd"))),
                new TextMessage.PluralCategoryCase(PluralCategory.Few, Message(new TextMessage.PoundPart(), Literal("rd"))),
                new TextMessage.PluralCategoryCase(PluralCategory.Other, Message(new TextMessage.PoundPart(), Literal("th")))
            ]));
        var whose = new TextMessage.SelectPart(
            0,
            [
                new TextMessage.SelectCase("female", Message(Literal("her"))),
                new TextMessage.SelectCase("other", Message(Literal("their")))
            ]);
        var turn = Message(
            new TextMessage.PluralPart(
                1,
                IsOrdinal: false,
                Offset: 1,
                [new TextMessage.PluralNumberCase(1, Message(Literal("You")))],
                [new TextMessage.PluralCategoryCase(PluralCategory.Other, Message(Literal("You and "), new TextMessage.PoundPart(), Literal(" others")))]),
            Literal(": "),
            whose,
            Literal(" turn"));
        var frenchLives = Message(
            new TextMessage.TextPart(0),
            Literal(" a "),
            new TextMessage.PluralPart(
                1,
                IsOrdinal: false,
                Offset: 0,
                [],
                [
                    new TextMessage.PluralCategoryCase(PluralCategory.One, Message(new TextMessage.PoundPart(), Literal(" vie"))),
                    new TextMessage.PluralCategoryCase(PluralCategory.Other, Message(new TextMessage.PoundPart(), Literal(" vies")))
                ]));
        var score = Message(Literal("Score: "), new TextMessage.NumberPart(1));
        Write(new TextsFile(
            "en",
            English,
            EnglishOrdinals,
            [
                new TextsFile.Text("title", Message(Literal("Outpost"))),
                new TextsFile.Text("lives", lives),
                new TextsFile.Text("place", place),
                new TextsFile.Text("turn", turn),
                new TextsFile.Text("score", score)
            ]));
        Write(new TextsFile(
            "fr",
            French,
            PluralRules.OnlyOther,
            [
                new TextsFile.Text("title", Message(Literal(frenchTitle))),
                new TextsFile.Text("lives", frenchLives)
            ]));
        var path = Path.Combine(_folder.FullName, LanguagesFile.Path);
        using var stream = File.Create(path);
        new LanguagesFile("en", ["en", "fr"]).Write(stream);
    }

    private void Write(TextsFile file)
    {
        var path = Path.Combine(_folder.FullName, TextsFile.GetPath(file.Language));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = File.Create(path);
        file.Write(stream);
    }

    private readonly ref struct Values(ReadOnlySpan<char> text, long number) : ITextValues
    {
        private readonly ReadOnlySpan<char> _text = text;
        private readonly long _number = number;

        public long GetNumber(int index)
        {
            return index == 1 ? _number : 0;
        }

        public ReadOnlySpan<char> GetText(int index)
        {
            return index == 0 ? _text : default;
        }
    }
}
