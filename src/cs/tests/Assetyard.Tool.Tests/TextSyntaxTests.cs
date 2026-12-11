// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine.SourceGenerators;

namespace bottlenoselabs.Assetyard.Tests;

public sealed class TextSyntaxTests
{
    [Fact]
    public void WordsAreOnePart()
    {
        var parts = Parse("Start the game");

        Assert.Equal([new TextLiteral("Start the game")], parts);
    }

    [Fact]
    public void ValuesAreInBraces()
    {
        var parts = Parse("Hello, {player}! Score: {score, number}.");

        Assert.Equal(
            [
                new TextLiteral("Hello, "),
                new TextValue("player", IsNumber: false),
                new TextLiteral("! Score: "),
                new TextValue("score", IsNumber: true),
                new TextLiteral(".")
            ],
            parts);
    }

    [Fact]
    public void PluralsHaveCasesAndPound()
    {
        var parts = Parse("{count, plural, =0 {no lives} one {# life} other {# lives}}");

        var plural = Assert.IsType<TextPlural>(Assert.Single(parts));
        Assert.Equal(("count", false, 0L), (plural.Name, plural.IsOrdinal, plural.Offset));
        Assert.Equal(3, plural.Cases.Count);
        Assert.Equal((0L, (string?)null), (plural.Cases[0].Number, plural.Cases[0].Category));
        Assert.Equal([new TextLiteral("no lives")], plural.Cases[0].Parts);
        Assert.Equal("one", plural.Cases[1].Category);
        Assert.Equal([new TextPound(), new TextLiteral(" life")], plural.Cases[1].Parts);
    }

    [Fact]
    public void OrdinalsAndOffsetsAreRead()
    {
        var ordinal = Assert.IsType<TextPlural>(Assert.Single(Parse("{place, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}")));
        var offset = Assert.IsType<TextPlural>(Assert.Single(Parse("{count, plural, offset:1 =1 {you} other {you and # more}}")));

        Assert.True(ordinal.IsOrdinal);
        Assert.Equal(4, ordinal.Cases.Count);
        Assert.Equal(1, offset.Offset);
    }

    [Fact]
    public void SelectChoosesWords()
    {
        var parts = Parse("{gender, select, female {her} male {his} other {their}} sword");

        var select = Assert.IsType<TextSelect>(parts[0]);

        Assert.Equal("gender", select.Name);
        Assert.Equal(["female", "male", "other"], select.Cases.Select(x => x.Keyword));
        Assert.Equal([new TextLiteral("their")], select.Cases[2].Parts);
    }

    [Fact]
    public void ApostrophesShowBracesAndThemselves()
    {
        Assert.Equal([new TextLiteral("Don't press {start}")], Parse("Don't press '{start}'"));
        Assert.Equal([new TextLiteral("l'inventaire")], Parse("l'inventaire"));
        Assert.Equal([new TextLiteral("It's 'quoted'")], Parse("It's ''quoted''"));
        Assert.Equal([new TextLiteral("# and #")], Parse("# and #"));
    }

    [Fact]
    public void PoundIsTheNumberOnlyInPlurals()
    {
        var plural = Assert.IsType<TextPlural>(Assert.Single(Parse("{count, plural, other {'#'# {kind, select, other {#}}}}")));

        var parts = plural.Cases[0].Parts;
        Assert.Equal(new TextLiteral("#"), parts[0]);
        Assert.Equal(new TextPound(), parts[1]);
        var select = Assert.IsType<TextSelect>(parts[3]);
        Assert.Equal([new TextLiteral("#")], select.Cases[0].Parts);
    }

    [Fact]
    public void ValuesAreFoundInOrder()
    {
        var parts = Parse("{player} has {count, plural, one {# {kind}} other {# {kind}s, {count}}} {gender, select, other {x}}");

        var values = TextSyntax.FindValues(parts, out var error);

        Assert.Null(error);
        Assert.Equal(
            [
                new TextValueInfo("player", TextValueKind.Text),
                new TextValueInfo("count", TextValueKind.Number),
                new TextValueInfo("kind", TextValueKind.Text),
                new TextValueInfo("gender", TextValueKind.Text)
            ],
            values);
    }

    [Fact]
    public void ValueThatIsANumberAndAChoiceIsRefused()
    {
        var parts = Parse("{count, number} {count, select, other {x}}");

        _ = TextSyntax.FindValues(parts, out var error);

        Assert.NotNull(error);
        Assert.Contains("'count'", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{", "starts a value")]
    [InlineData("}", "without a '{'")]
    [InlineData("{0}", "names")]
    [InlineData("{count", "ends with a '}'")]
    [InlineData("{count, plural, one {# life}}", "no case other")]
    [InlineData("{count, plural, uno {#} other {#}}", "'uno' isn't a case")]
    [InlineData("{count, plural, one {#} one {#} other {#}}", "one twice")]
    [InlineData("{count, plural, one # other {#}}", "in braces")]
    [InlineData("{count, plural, =1.5 {#} other {#}}", "whole number")]
    [InlineData("{count, plural, other {#}", "no '}' at its end")]
    [InlineData("{gender, select, female {her}}", "no case other")]
    [InlineData("{when, date}", "isn't something texts can show")]
    [InlineData("{price, number, currency}", "whole number")]
    [InlineData("{count, plurals, other {#}}", "'plurals' isn't a kind of value")]
    [InlineData("{a, select, other {{b, select, other {{c, select, other {{d, select, other {{e, select, other {{f, select, other {{g, select, other {{h, select, other {x}}}}}}}}}}}}}}}}", "nest")]
    public void MistakesAreExplained(string text, string explanation)
    {
        _ = TextSyntax.Parse(text, out var error);

        Assert.NotNull(error);
        Assert.Contains(explanation, error, StringComparison.Ordinal);
    }

    private static IReadOnlyList<TextPart> Parse(string text)
    {
        var parts = TextSyntax.Parse(text, out var error);
        Assert.Null(error);
        return parts;
    }
}
