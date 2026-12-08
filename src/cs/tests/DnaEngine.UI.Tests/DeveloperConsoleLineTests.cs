// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.UI.Tests;

/// <summary>
///     The line that's typed in the developer menu's console: editing it, the lines that ran, and Tab.
/// </summary>
public sealed class DeveloperConsoleLineTests
{
    private readonly Commands _commands = CreateCommands();

    [Fact]
    public void WhatsTypedGoesWhereTheCaretIs()
    {
        var line = new DeveloperConsoleLine(_commands);

        line.Insert("hurt 10");
        line.MoveCaret(-1, isWord: false);
        line.MoveCaret(-1, isWord: false);
        line.Insert("2");

        Assert.Equal("hurt 210", line.Text.ToString());
        Assert.Equal(6, line.Caret);
    }

    [Fact]
    public void OnlyTheFirstLineOfWhatsPastedIsTypedAndTabsAreSpaces()
    {
        var line = new DeveloperConsoleLine(_commands);

        line.Insert("load\ta.glb\nload b.glb");

        Assert.Equal("load a.glb", line.Text.ToString());
    }

    [Fact]
    public void BackspaceDeletesACharacterOrAWord()
    {
        var line = new DeveloperConsoleLine(_commands);
        line.Insert("load Models/Crate.glb");

        line.DeleteBackward(isWord: true);
        Assert.Equal("load ", line.Text.ToString());

        line.DeleteBackward(isWord: false);
        Assert.Equal("load", line.Text.ToString());
    }

    [Fact]
    public void ACharacterOfTwoCharsIsDeletedAndPassedWhole()
    {
        var line = new DeveloperConsoleLine(_commands);
        line.Insert("a😀b");

        line.MoveCaret(-1, isWord: false);
        line.MoveCaret(-1, isWord: false);
        Assert.Equal(1, line.Caret);
        line.DeleteForward(isWord: false);

        Assert.Equal("ab", line.Text.ToString());
    }

    [Fact]
    public void TheCaretMovesByWords()
    {
        var line = new DeveloperConsoleLine(_commands);
        line.Insert("speed 0.5 high");

        line.MoveCaret(-1, isWord: true);
        Assert.Equal(10, line.Caret);
        line.MoveCaret(-1, isWord: true);
        Assert.Equal(6, line.Caret);
        line.MoveCaret(1, isWord: true);
        Assert.Equal(9, line.Caret);
        line.MoveCaretTo(isEnd: false);
        Assert.Equal(0, line.Caret);
    }

    [Fact]
    public void UpAndDownGoThroughTheLinesThatRanAndBackToWhatsTyped()
    {
        var line = new DeveloperConsoleLine(_commands);
        Submit(line, "load a.glb");
        Submit(line, "speed 2");
        line.Insert("sp");

        line.ShowHistory(-1);
        Assert.Equal("speed 2", line.Text.ToString());
        line.ShowHistory(-1);
        line.ShowHistory(-1);
        Assert.Equal("load a.glb", line.Text.ToString());
        line.ShowHistory(1);
        line.ShowHistory(1);

        Assert.Equal("sp", line.Text.ToString());
    }

    [Fact]
    public void TheHistoryHasALineOnceInARowAndNoEmptyOnes()
    {
        var line = new DeveloperConsoleLine(_commands);

        Submit(line, "speed 2");
        Submit(line, "  speed 2 ");
        Submit(line, "   ");

        Assert.Equal(["speed 2"], line.History);
        Assert.True(line.Text.IsEmpty);
    }

    [Fact]
    public void TabCompletesANameAsFarAsTheCandidatesGoThenToEachInTurn()
    {
        var line = new DeveloperConsoleLine(_commands);
        line.Insert("l");

        Assert.True(line.Complete(isBackward: false));
        Assert.Equal("lo", line.Text.ToString());
        Assert.Equal("load   log   log-file", line.Hint);

        line.Complete(isBackward: false);
        Assert.Equal("load", line.Text.ToString());
        line.Complete(isBackward: false);
        Assert.Equal("log", line.Text.ToString());
        line.Complete(isBackward: true);
        Assert.Equal("load", line.Text.ToString());
        line.Complete(isBackward: true);
        Assert.Equal("log-file", line.Text.ToString());
    }

    [Fact]
    public void TabCompletesTheOnlyCandidateWithASpaceAfterIt()
    {
        var line = new DeveloperConsoleLine(_commands);
        line.Insert("SP");

        line.Complete(isBackward: false);

        Assert.Equal("speed ", line.Text.ToString());
        Assert.Equal("speed [factor] [quality] - Changes how fast the game goes", line.Hint);
    }

    [Fact]
    public void TabCompletesAnArgumentThatCanOnlyBeAFewThings()
    {
        var line = new DeveloperConsoleLine(_commands);
        line.Insert("speed 1 m");

        line.Complete(isBackward: false);

        Assert.Equal("speed 1 Medium ", line.Text.ToString());
    }

    [Fact]
    public void TabDoesNothingWithoutCandidates()
    {
        var line = new DeveloperConsoleLine(_commands);
        line.Insert("load \"Models/");

        Assert.False(line.Complete(isBackward: false));
        line.SetText("speed 1 x");
        Assert.False(line.Complete(isBackward: false));
        Assert.Equal("speed 1 x", line.Text.ToString());
    }

    [Fact]
    public void TheHintSaysWhichCommandsAreMeantOrThatThereIsNone()
    {
        var line = new DeveloperConsoleLine(_commands);
        Assert.False(line.IsHintAProblem);

        line.Insert("lo");
        Assert.Equal("load   log   log-file", line.Hint);

        line.SetText("jump");
        Assert.True(line.IsHintAProblem);
        Assert.Equal("There's no command named 'jump'. help lists them.", line.Hint);
    }

    [Theory]
    [InlineData("speed", 3, 0, 0)]
    [InlineData("speed 0.5", 9, 6, 1)]
    [InlineData("speed 0.5 ", 10, 10, 2)]
    [InlineData("load \"Old crate", 15, 5, 1)]
    [InlineData("load \"Old crate\" x", 18, 17, 2)]
    [InlineData("load \"a \\\" b\" x", 15, 14, 2)]
    public void AWordIsWhereCommandsSplitsALine(
        string text,
        int caret,
        int start,
        int index)
    {
        var word = DeveloperConsoleLine.FindWord(text, caret);

        Assert.Equal((start, index), (word.Start, word.Index));
        Assert.Equal(text.Length > start && text[start] == '"', word.IsQuoted);
    }

    private static void Submit(DeveloperConsoleLine line, string text)
    {
        line.SetText(text);
        line.Submit();
    }

    private static Commands CreateCommands()
    {
        var commands = new Commands();
        foreach (var name in new[] { "load", "log", "log-file" })
        {
            commands.Add(new Command(name, "Does something", _ => string.Empty));
        }

        commands.Add(new Command("speed", "Changes how fast the game goes", _ => string.Empty)
        {
            Parameters =
            [
                new CommandParameter("factor", "float") { IsOptional = true },
                new CommandParameter("quality", "Quality") { IsOptional = true, Choices = ["Low", "Medium", "High"] }
            ]
        });
        return commands;
    }
}
