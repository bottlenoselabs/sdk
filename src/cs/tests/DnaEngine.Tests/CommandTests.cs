// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     Commands made by hand: running them, their arguments, and help. Those of attributes are in <see cref="GeneratedCommandTests" />.
/// </summary>
public sealed class CommandTests
{
    [Fact]
    public void HelpIsAlwaysThere()
    {
        var commands = new Commands();
        commands.Add(new Command("jump", "Jumps", static _ => "Jumped."));

        Assert.True(commands.TryRun("help", out var output));
        Assert.Equal("Commands:\n  help [command] - Lists the commands, or tells what one does\n  jump - Jumps", output);
        Assert.True(commands.TryRun("help jump", out output));
        Assert.Equal("jump - Jumps", output);
        Assert.False(commands.TryRun("help fly", out output));
        Assert.Equal("There's no command named 'fly'.", output);
    }

    [Fact]
    public void ACommandRunsWithItsArguments()
    {
        var commands = new Commands();
        var arguments = Array.Empty<string>();
        commands.Add(new Command("say", "Says something", Say)
        {
            Parameters = [new CommandParameter("text", "string"), new CommandParameter("times", "int") { IsOptional = true }]
        });

        Assert.True(commands.TryRun("""  SAY  "Hello, \"you\"" 2 """, out var output));
        Assert.Equal("Said.", output);
        Assert.Equal(["Hello, \"you\"", "2"], arguments);
        Assert.True(commands.TryRun("say hello", out _));
        Assert.Equal(["hello"], arguments);
        Assert.True(commands.TryRun("say", ["hi", "3"], out _));
        Assert.Equal(["hi", "3"], arguments);

        string Say(ReadOnlySpan<string> given)
        {
            arguments = given.ToArray();
            return "Said.";
        }
    }

    [Theory]
    [InlineData("say", "say takes 1 to 2 arguments: say <text> [times]")]
    [InlineData("say a b c", "say takes 1 to 2 arguments: say <text> [times]")]
    [InlineData("say \"a", "A quote isn't closed.")]
    [InlineData("shout a", "There's no command named 'shout'. Type help to see them.")]
    public void AWrongLineSaysWhy(string line, string error)
    {
        var commands = new Commands();
        commands.Add(new Command("say", "Says something", static _ => "Said.")
        {
            Parameters = [new CommandParameter("text", "string"), new CommandParameter("times", "int") { IsOptional = true }]
        });

        Assert.False(commands.TryRun(line, out var output));
        Assert.Equal(error, output);
    }

    [Fact]
    public void AnEmptyLineRunsNothing()
    {
        var commands = new Commands();

        Assert.False(commands.TryRun("   ", out var output));
        Assert.Equal(string.Empty, output);
    }

    [Fact]
    public void ACommandThatCantRunNowSaysWhy()
    {
        var commands = new Commands();
        commands.Add(new Command("refuse", "Refuses", static _ => throw new InvalidOperationException("Not now.")));

        Assert.False(commands.TryRun("refuse", out var output));
        Assert.Equal("Not now.", output);
    }

    [Theory]
    [InlineData("a b  c", new[] { "a", "b", "c" })]
    [InlineData("\"a b\" c", new[] { "a b", "c" })]
    [InlineData("a\"b c\"d", new[] { "ab cd" })]
    [InlineData("\"\"", new[] { "" })]
    [InlineData("\"C:\\\\Games\\\\\" \\n", new[] { "C:\\Games\\", "\\n" })]
    [InlineData("", new string[0])]
    public void LinesAreSplitIntoWords(string line, string[] words)
    {
        var split = new List<string>();

        Assert.True(Commands.TrySplit(line, split, out _));
        Assert.Equal(words, split);
    }

    [Theory]
    [InlineData("crate")]
    [InlineData("Models/Old crate.glb")]
    [InlineData("say \"hi\"")]
    [InlineData("C:\\Games\\")]
    [InlineData("")]
    public void AQuotedArgumentIsOneWord(string argument)
    {
        var split = new List<string>();

        Assert.True(Commands.TrySplit("load " + Commands.Quote(argument), split, out _));
        Assert.Equal(["load", argument], split);
    }

    [Fact]
    public void TwoCommandsCantHaveTheSameName()
    {
        var commands = new Commands();
        commands.Add(new Command("jump", "Jumps", static _ => string.Empty));

        var exception = Assert.Throws<InvalidOperationException>(() => commands.Add(new Command("JUMP", "Jumps", static _ => string.Empty)));
        Assert.Equal("There's a command named 'JUMP' already.", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("quote\"d")]
    [InlineData("tab\t")]
    public void ANameCantHaveSpacesOrQuotes(string name)
    {
        Assert.Throws<ArgumentException>(() => new Command(name, "Does something", static _ => string.Empty));
    }

    [Fact]
    public void OnlyTheLastParametersCanBeOptional()
    {
        Assert.Throws<ArgumentException>(() => new Command("say", "Says something", static _ => string.Empty)
        {
            Parameters = [new CommandParameter("times", "int") { IsOptional = true }, new CommandParameter("text", "string")]
        });
    }

    [Fact]
    public void TheCommandsOfAnObjectAreRemovedWithIt()
    {
        var commands = new Commands();
        var door = new Door();
        commands.Add(new Command("jump", "Jumps", static _ => string.Empty));
        var version = commands.Version;
        commands.Add(door);

        Assert.True(commands.TryGet("open", out _));
        Assert.True(commands.TryGet("close", out _));
        Assert.Equal(version + 2, commands.Version);
        commands.Remove(door);
        Assert.False(commands.TryGet("open", out _));
        Assert.False(commands.TryGet("close", out _));
        Assert.Equal(["help", "jump"], ToNames(commands));

        // The object can add them again, and one alone can be removed, but not another with its name
        commands.Add(door);
        Assert.True(commands.TryGet("OPEN", out var open));
        Assert.False(commands.Remove(new Command("open", "Opens", static _ => string.Empty)));
        Assert.True(commands.Remove(open));
        Assert.Equal(["help", "jump", "close"], ToNames(commands));
    }

    [Theory]
    [InlineData(new[] { "Game" }, new string[0])]
    [InlineData(new[] { "Game", "--command", "speed 2", "--fullscreen", "--command=load crate" }, new[] { "speed 2", "load crate" })]
    [InlineData(new[] { "Game", "--command=", "--command" }, new[] { "" })]
    public void TheCommandLineHasCommandsToRunAtTheStart(string[] arguments, string[] commands)
    {
        Assert.Equal(commands, ApplicationOptions.GetStartCommands(arguments));
    }

    private static string[] ToNames(Commands commands)
    {
        var names = new List<string>();
        foreach (var command in commands)
        {
            names.Add(command.Name);
        }

        return [.. names];
    }

    private sealed class Door : ICommandProvider
    {
        public void AddCommands(Commands commands)
        {
            commands.Add(new Command("open", "Opens the door", static _ => "Opened."));
            commands.Add(new Command("close", "Closes the door", static _ => "Closed."));
        }
    }
}
