// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard.Tests;

public sealed class CldrPluralsTests
{
    public static TheoryData<bool> Kinds => [false, true];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryLanguagesRulesPickTheirExamples(bool isOrdinal)
    {
        var plurals = isOrdinal ? CldrPlurals.Ordinals : CldrPlurals.Cardinals;
        var checkedCount = 0;
        foreach (var locale in plurals.Locales)
        {
            var rules = plurals.GetRules(locale);
            foreach (var (category, text) in plurals.GetRuleTexts(locale))
            {
                foreach (var number in CldrPlurals.ReadWholeNumberSamples(text, out _))
                {
                    Assert.True(category == rules.Select(number), $"{locale}: {number} is {category}, not {rules.Select(number)}");
                    checkedCount++;
                }
            }
        }

        Assert.True(checkedCount > 1000, $"Only {checkedCount} examples");
    }

    [Fact]
    public void LanguagesFallBackToWhatTheyreFrom()
    {
        var plurals = CldrPlurals.Cardinals;

        Assert.Equal("pt-PT", plurals.FindLocale("pt-PT"));
        Assert.Equal("pt", plurals.FindLocale("pt-BR"));
        Assert.Equal("zh", plurals.FindLocale("zh-Hant-TW"));
        Assert.Null(plurals.FindLocale("xx"));
    }

    [Fact]
    public void LanguagesHaveTheirOwnForms()
    {
        var english = CldrPlurals.Cardinals.GetRules("en");
        var polish = CldrPlurals.Cardinals.GetRules("pl");
        var french = CldrPlurals.Cardinals.GetRules("fr");
        var ordinals = CldrPlurals.Ordinals.GetRules("en");

        Assert.Equal([PluralCategory.One, PluralCategory.Other, PluralCategory.Other], new long[] { 1, 0, 2 }.Select(english.Select));
        Assert.Equal([PluralCategory.One, PluralCategory.Few, PluralCategory.Many, PluralCategory.Few], new long[] { 1, 3, 5, 22 }.Select(polish.Select));
        Assert.Equal([PluralCategory.One, PluralCategory.One, PluralCategory.Other, PluralCategory.Many], new long[] { 0, 1, 2, 1_000_000 }.Select(french.Select));
        Assert.Equal([PluralCategory.One, PluralCategory.Two, PluralCategory.Few, PluralCategory.Other, PluralCategory.Other], new long[] { 1, 2, 3, 11, 4 }.Select(ordinals.Select));
        Assert.Equal(PluralCategory.One, english.Select(-1));
        Assert.Equal(PluralCategory.Other, english.Select(long.MinValue));
    }

    [Fact]
    public void ExactNumbersCanCoverAForm()
    {
        var plurals = CldrPlurals.Cardinals;

        Assert.True(plurals.IsCovered("en", PluralCategory.One, new HashSet<long> { 1 }));
        Assert.False(plurals.IsCovered("fr", PluralCategory.One, new HashSet<long> { 1 }));
        Assert.True(plurals.IsCovered("fr", PluralCategory.One, new HashSet<long> { 0, 1 }));
        Assert.False(plurals.IsCovered("pl", PluralCategory.Few, new HashSet<long> { 2, 3, 4 }));
        Assert.True(plurals.IsCovered("cs", PluralCategory.Many, new HashSet<long>()));
        Assert.True(plurals.IsCovered("fr", PluralCategory.Many, new HashSet<long>()));
    }
}
