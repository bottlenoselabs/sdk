// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.UI.Tests;

/// <summary>
///     The lines of the developer menu's pages, which come from the commands' pages, and how it changes numbers.
/// </summary>
public sealed class DeveloperMenuItemTests
{
    [Fact]
    public void TheFirstPageHasThePagesOfTheCommandsAndTheConsole()
    {
        var commands = CreateCommands();
        var items = new List<DeveloperMenuItem>();

        DeveloperMenuItem.GetItems(commands, string.Empty, items);

        Assert.Equal(
            [
                (DeveloperMenuItemKind.Page, "Game", "Game"),
                (DeveloperMenuItemKind.Page, "Settings", "Settings"),
                (DeveloperMenuItemKind.Console, "Console", string.Empty)
            ],
            items.Select(item => (item.Kind, item.Name, item.Path)));
    }

    [Fact]
    public void APageHasItsPagesThenItsCommandsInTheOrderTheyWereAdded()
    {
        var commands = CreateCommands();
        var items = new List<DeveloperMenuItem>();

        DeveloperMenuItem.GetItems(commands, "Game", items);

        Assert.Equal(
            [
                (DeveloperMenuItemKind.Page, "State", "Game/State"),
                (DeveloperMenuItemKind.Page, "Stateless", "Game/Stateless"),
                (DeveloperMenuItemKind.Command, "speed", "Game"),
                (DeveloperMenuItemKind.Command, "hurt", "Game")
            ],
            items.Select(item => (item.Kind, item.Name, item.Path)));
        Assert.Same(commands[1], items[2].Command);
    }

    [Fact]
    public void APageWhoseNameStartsTheSameIsntInIt()
    {
        var commands = CreateCommands();
        var items = new List<DeveloperMenuItem>();

        DeveloperMenuItem.GetItems(commands, "Game/State", items);

        Assert.Equal(["is-paused"], items.Select(item => item.Name));
    }

    [Fact]
    public void ALineShowsAVariablesValueWithArrowsWhenTheyChangeIt()
    {
        var volume = 0.5;
        var command = new Command("volume", "How loud", _ => string.Empty)
        {
            Variable = CommandVariable.Number(() => volume, FormatVolume, isInteger: false, isReadOnly: false)
        };
        var item = new DeveloperMenuItem(DeveloperMenuItemKind.Command, command.Name, "Settings", command);

        Assert.Equal("0.5", FormatValue(item, isFocused: false));
        Assert.Equal("< 0.5 >", FormatValue(item, isFocused: true));
        Assert.True(item.IsChangeable);
        Assert.False(item.IsValueDim);

        bool FormatVolume(Span<char> destination, out int charsWritten)
        {
            return volume.TryFormat(destination, out charsWritten, provider: System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    [Fact]
    public void ALineShowsAValueThatCantBeSetAsItIs()
    {
        var command = new Command("health", "The player's health", _ => string.Empty)
        {
            Variable = CommandVariable.Text(Format64, isReadOnly: true)
        };
        var item = new DeveloperMenuItem(DeveloperMenuItemKind.Command, command.Name, "Game", command);

        Assert.Equal("64", FormatValue(item, isFocused: true));
        Assert.False(item.IsChangeable);
        Assert.True(item.IsValueDim);

        static bool Format64(Span<char> destination, out int charsWritten)
        {
            "64".CopyTo(destination);
            charsWritten = 2;
            return true;
        }
    }

    [Fact]
    public void ALineShowsACommandsArgumentsAndAPagesArrow()
    {
        var hurt = new Command("hurt", "Hurts the player", _ => string.Empty)
        {
            Parameters = [new CommandParameter("damage", "int"), new CommandParameter("times", "int") { IsOptional = true }]
        };
        var look = new Command("look", "Where the player looks", _ => string.Empty);

        Assert.Equal("<damage> [times]", FormatValue(new DeveloperMenuItem(DeveloperMenuItemKind.Command, "hurt", "Game", hurt), false));
        Assert.Equal(string.Empty, FormatValue(new DeveloperMenuItem(DeveloperMenuItemKind.Command, "look", "Game", look), false));
        Assert.Equal(">", FormatValue(new DeveloperMenuItem(DeveloperMenuItemKind.Page, "Game", "Game", null), false));
    }

    [Fact]
    public void AValueThatDoesntFitIsDots()
    {
        var command = new Command("story", "The whole story", _ => string.Empty)
        {
            Variable = CommandVariable.Text((Span<char> destination, out int charsWritten) => { charsWritten = 0; return false; }, isReadOnly: true)
        };

        Assert.Equal("...", FormatValue(new DeveloperMenuItem(DeveloperMenuItemKind.Command, "story", "Game", command), false));
    }

    [Theory]
    // On a step, off one, and nearly on one, as 0.1 + 0.2 is
    [InlineData(0.35, 1, 0.4)]
    [InlineData(0.37, 1, 0.4)]
    [InlineData(0.37, -1, 0.35)]
    [InlineData(0.30000000000000004, 1, 0.35)]
    [InlineData(0.30000000000000004, -1, 0.25)]
    // Not past the range
    [InlineData(0.98, 1, 1)]
    [InlineData(0.02, -1, 0)]
    public void ANumberChangesToTheNextStepInsideItsRange(
        double value,
        int direction,
        double expected)
    {
        var variable = CommandVariable.Number(() => value, Format, isInteger: false, isReadOnly: false, minimum: 0, maximum: 1, step: 0.05);

        Assert.Equal(expected, DeveloperMenuItem.Step(variable, value, direction));
    }

    [Fact]
    public void AWholeNumberChangesByOneWithoutARange()
    {
        var variable = CommandVariable.Number(() => -3, Format, isInteger: true, isReadOnly: false);

        Assert.Equal(-4, DeveloperMenuItem.Step(variable, -3, -1));
        Assert.Equal(-2, DeveloperMenuItem.Step(variable, -3, 1));
    }

    [Fact]
    public void TheLineThatSetsANumberIsTheSameInEveryLanguage()
    {
        var command = new Command("volume", "How loud", _ => string.Empty);
        var culture = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
        try
        {
            Assert.Equal("volume 0.4", DeveloperMenuItem.SetLine(command, 0.4));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = culture;
        }
    }

    private static string FormatValue(DeveloperMenuItem item, bool isFocused)
    {
        var value = new char[96];
        return new string(value, 0, item.FormatValue(value, isFocused));
    }

    private static bool Format(Span<char> destination, out int charsWritten)
    {
        charsWritten = 0;
        return true;
    }

    private static Commands CreateCommands()
    {
        var commands = new Commands();
        commands.Add(new Command("speed", "How fast the game goes", _ => string.Empty) { Menu = "Game" });
        commands.Add(new Command("is-paused", "Whether the game is paused", _ => string.Empty) { Menu = "Game/State" });
        commands.Add(new Command("volume", "How loud the game is", _ => string.Empty) { Menu = "Settings" });
        commands.Add(new Command("hurt", "Hurts the player", _ => string.Empty) { Menu = "Game" });
        commands.Add(new Command("noisy", "Only in the console", _ => string.Empty));
        commands.Add(new Command("other", "In a page whose name starts the same", _ => string.Empty) { Menu = "Game/Stateless" });
        return commands;
    }
}
