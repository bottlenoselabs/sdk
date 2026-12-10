// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class CommandTests
{
    [Fact]
    public void HelpIsAlwaysThere()
    {
        var commands = new Commands();
        commands.Add(new Command("jump", "Jumps", static _ => "Jumped."));

        var result = commands.Run("help");
        Assert.False(result.IsProblem);
        Assert.Equal("Commands:\n  help [command] - Lists the commands, or tells what one does\n  jump - Jumps", result.Output);
        result = commands.Run("help jump");
        Assert.False(result.IsProblem);
        Assert.Equal("jump - Jumps", result.Output);

        var problem = commands.Run("help fly").Problem;
        Assert.NotNull(problem);
        Assert.Equal(CommandProblemKind.UnknownCommand, problem.Kind);
        Assert.Equal("There's no command named 'fly'.", problem.Message);
        Assert.Equal("help", problem.Command);
        Assert.Equal("command", problem.Parameter);
        Assert.Equal("fly", problem.Argument);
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

        var result = commands.Run("""  SAY  "Hello, \"you\"" 2 """);
        Assert.False(result.IsProblem);
        Assert.Equal("Said.", result.Output);
        Assert.Equal(["Hello, \"you\"", "2"], arguments);
        Assert.False(commands.Run("say hello").IsProblem);
        Assert.Equal(["hello"], arguments);
        Assert.False(commands.Run("say", ["hi", "3"]).IsProblem);
        Assert.Equal(["hi", "3"], arguments);

        CommandResult Say(ReadOnlySpan<string> given)
        {
            arguments = given.ToArray();
            return "Said.";
        }
    }

    [Theory]
    [InlineData("say", CommandProblemKind.WrongArgumentCount, "say takes 1 to 2 arguments: say <text> [times]")]
    [InlineData("say a b c", CommandProblemKind.WrongArgumentCount, "say takes 1 to 2 arguments: say <text> [times]")]
    [InlineData("say \"a", CommandProblemKind.QuoteNotClosed, "A quote isn't closed.")]
    [InlineData("shout a", CommandProblemKind.UnknownCommand, "There's no command named 'shout'. Type help to see them.")]
    [InlineData("   ", CommandProblemKind.NoCommand, "There's no command to run.")]
    public void AWrongLineSaysWhy(
        string line,
        CommandProblemKind kind,
        string message)
    {
        var commands = new Commands();
        commands.Add(new Command("say", "Says something", static _ => "Said.")
        {
            Parameters = [new CommandParameter("text", "string"), new CommandParameter("times", "int") { IsOptional = true }]
        });

        var problem = commands.Run(line).Problem;
        Assert.NotNull(problem);
        Assert.Equal(kind, problem.Kind);
        Assert.Equal(message, problem.Message);
    }

    [Fact]
    public void AWrongArgumentCountSaysTheCommandAndItsUsage()
    {
        var commands = new Commands();
        commands.Add(new Command("say", "Says something", static _ => "Said.")
        {
            Parameters = [new CommandParameter("text", "string")]
        });

        var problem = commands.Run("say a b").Problem;
        Assert.NotNull(problem);
        Assert.Equal("say", problem.Command);
        Assert.Equal("say <text>", problem.Usage);
    }

    [Fact]
    public void ACommandThatCantRunNowSaysWhy()
    {
        var commands = new Commands();
        commands.Add(new Command("refuse", "Refuses", static _ => CommandProblem.NotPossible("Not now."))
        {
            Parameters = [new CommandParameter("reason", "string") { IsOptional = true }]
        });

        var problem = commands.Run("refuse").Problem;
        Assert.NotNull(problem);
        Assert.Equal(CommandProblemKind.NotPossible, problem.Kind);
        Assert.Equal("Not now.", problem.Message);
        Assert.Equal("refuse", problem.Command);
        Assert.Equal("refuse [reason]", problem.Usage);
    }

    [Fact]
    public void ACommandThatFailsGivesTheError()
    {
        var commands = new Commands();
        var error = new Error(ErrorCode.FileMissing, "The save is missing.");
        commands.Add(new Command("load", "Loads", _ => error));

        var problem = commands.Run("load").Problem;
        Assert.NotNull(problem);
        Assert.Equal(CommandProblemKind.Failed, problem.Kind);
        Assert.Equal("The save is missing.", problem.Message);
        Assert.Equal(error, problem.Error);
        Assert.Equal("load", problem.Command);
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

        Assert.True(Commands.TrySplit(line, split));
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

        Assert.True(Commands.TrySplit("load " + Commands.Quote(argument), split));
        Assert.Equal(["load", argument], split);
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
