// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine.SourceGenerators;

namespace bottlenoselabs.Assetyard.Tests;

public sealed class TextsJsonTests
{
    [Fact]
    public void TextsAreReadWithWhereTheyAre()
    {
        var entries = TextsJson.Read("\uFEFF{\n  \"title\": \"Outpost\",\n  \"menu.start\": \"Start \\\"now\\\"\\n\\u00e9\"\n}\n", out var error);

        Assert.Null(error);
        Assert.Equal(2, entries.Count);
        Assert.Equal(("title", "Outpost"), (entries[0].Key, entries[0].Value));
        Assert.Equal(("menu.start", "Start \"now\"\né"), (entries[1].Key, entries[1].Value));
        Assert.Equal((2, 2, 12), (entries[1].Position.Line, entries[1].Position.Column, entries[1].Position.Length));
    }

    [Fact]
    public void EmptyObjectHasNoTexts()
    {
        Assert.Empty(TextsJson.Read("{ }", out var error));
        Assert.Null(error);
    }

    [Theory]
    [InlineData("[]", "JSON object", 0)]
    [InlineData("{ \"a\": \"x\", \"a\": \"y\" }", "two texts named 'a'", 0)]
    [InlineData("{ \"a\": 3 }", "even when it's a number", 0)]
    [InlineData("{ \"menu\": { \"start\": \"Start\" } }", "\"menu.start\"", 0)]
    [InlineData("{ \"a\": \"x\" \"b\": \"y\" }", "',' comes between", 0)]
    [InlineData("{ \"a\": \"x\", }", "name of a text", 0)]
    [InlineData("{ \"a\": \"x\" } {", "goes on", 0)]
    [InlineData("{ \"a\": \"\\q\" }", "isn't a JSON escape", 0)]
    [InlineData("{ \"a\": \"\\u00g9\" }", "four hexadecimal digits", 0)]
    [InlineData("{\n\n  \"a\": \"x", "no closing quote", 2)]
    public void MistakesAreExplainedWhereTheyAre(
        string json,
        string explanation,
        int line)
    {
        _ = TextsJson.Read(json, out var error);

        Assert.NotNull(error);
        Assert.Contains(explanation, error.Message, StringComparison.Ordinal);
        Assert.Equal(line, error.Position.Line);
    }
}
