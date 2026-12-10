// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class GeneratedCommandTests
{
    private enum Quality
    {
        Low,
        Medium,
        High
    }

    [Fact]
    public void CommandsAreAddedInTheOrderTheyreDeclared()
    {
        var commands = Create(out _);

        Assert.Equal(
            ["help", "is-paused", "shadow-quality", "volume", "enemy-count", "player-name", "load", "speed", "refuse", "save", "count-saves"],
            ToNames(commands));
        Assert.True(commands.TryGet("is-paused", out var isPaused));
        Assert.Equal("Fixture/State", isPaused.Menu);
        Assert.False(isPaused.IsDeveloper);
        Assert.True(commands.TryGet("load", out var load));
        Assert.Equal("Fixture", load.Menu);
        Assert.True(load.IsDeveloper);
    }

    [Fact]
    public void AMethodsArgumentsAreReadAndWhatItReturnsIsItsOutput()
    {
        var commands = Create(out var fixture);

        var output = Run(commands, "load \"Models/Old crate.glb\"");
        Assert.Equal("true", output);
        Assert.Equal("Models/Old crate.glb", fixture.LoadedPath);
        output = Run(commands, "speed");
        Assert.Equal("1 High", output);
        output = Run(commands, "speed 0.5 low");
        Assert.Equal("0.5 Low", output);
    }

    [Theory]
    [InlineData("load", CommandProblemKind.WrongArgumentCount, "load takes 1 argument: load <path>")]
    [InlineData("speed 9", CommandProblemKind.ArgumentOutOfRange, "factor can't be 9: it's from 0 to 4.")]
    [InlineData("speed fast", CommandProblemKind.ArgumentNotParsed, "factor can't be 'fast': it's of type float.")]
    [InlineData("speed 1 1", CommandProblemKind.ArgumentNotParsed, "quality can't be '1': it's one of Low, Medium, High.")]
    [InlineData("is-paused maybe", CommandProblemKind.ArgumentNotParsed, "value can't be 'maybe': it's true or false.")]
    [InlineData("volume 2", CommandProblemKind.ArgumentOutOfRange, "value can't be 2: it's from 0 to 1.")]
    [InlineData("enemy-count 4", CommandProblemKind.WrongArgumentCount, "enemy-count takes no arguments: enemy-count")]
    [InlineData("refuse", CommandProblemKind.NotPossible, "Not now.")]
    [InlineData("save full", CommandProblemKind.Failed, "The disk is full.")]
    [InlineData("count-saves true", CommandProblemKind.Failed, "The saves can't be read.")]
    public void AWrongArgumentSaysWhy(
        string line,
        CommandProblemKind kind,
        string message)
    {
        var commands = Create(out _);

        var problem = commands.Run(line).Problem;
        Assert.NotNull(problem);
        Assert.Equal(kind, problem.Kind);
        Assert.Equal(message, problem.Message);
    }

    [Fact]
    public void AnArgumentThatIsntReadSaysWhichOne()
    {
        var commands = Create(out _);

        var problem = commands.Run("speed 1 fast").Problem;
        Assert.NotNull(problem);
        Assert.Equal("speed", problem.Command);
        Assert.Equal("speed [factor] [quality]", problem.Usage);
        Assert.Equal("quality", problem.Parameter);
        Assert.Equal("fast", problem.Argument);
        Assert.Equal(ErrorCode.NotParsed, problem.Error?.Code);
    }

    [Fact]
    public void AMethodThatGivesAResultHasTheErrorAsItsProblemAndTheValueAsItsOutput()
    {
        var commands = Create(out _);

        Assert.Equal(string.Empty, Run(commands, "save slot"));
        Assert.Equal("2", Run(commands, "count-saves"));
        var problem = commands.Run("save full").Problem;
        Assert.NotNull(problem);
        Assert.Equal(ErrorCode.FileUnwritable, problem.Error?.Code);
        Assert.Equal("save", problem.Command);
    }

    [Fact]
    public void APropertyIsAVariable()
    {
        var commands = Create(out var fixture);

        var output = Run(commands, "is-paused");
        Assert.Equal("false", output);
        output = Run(commands, "is-paused on");
        Assert.Equal("true", output);
        Assert.True(fixture.IsPaused);
        output = Run(commands, "shadow-quality HIGH");
        Assert.Equal("High", output);
        output = Run(commands, "volume 0.25");
        Assert.Equal("0.25", output);
        Assert.Equal(0.25f, fixture.Volume);
        output = Run(commands, "player-name \"Grace Hopper\"");
        Assert.Equal("Grace Hopper", output);

        var isPaused = GetVariable(commands, "is-paused");
        Assert.Equal((CommandVariableKind.Boolean, false, true), (isPaused.Kind, isPaused.IsReadOnly, isPaused.GetBoolean()));
        var shadowQuality = GetVariable(commands, "shadow-quality");
        Assert.Equal(CommandVariableKind.Choice, shadowQuality.Kind);
        Assert.Equal(["Low", "Medium", "High"], shadowQuality.Choices);
        Assert.Equal(2, shadowQuality.GetChoice());
        var volume = GetVariable(commands, "volume");
        Assert.Equal((CommandVariableKind.Number, false, 0d, 1d, 0.05d), (volume.Kind, volume.IsInteger, volume.Minimum, volume.Maximum, volume.Step));
        Assert.Equal(0.25, volume.GetNumber());
        var enemyCount = GetVariable(commands, "enemy-count");
        Assert.Equal((CommandVariableKind.Number, true, true, 1d), (enemyCount.Kind, enemyCount.IsInteger, enemyCount.IsReadOnly, enemyCount.Step));
        Assert.Equal(CommandVariableKind.Text, GetVariable(commands, "player-name").Kind);
        Assert.Equal("Grace Hopper", Format(GetVariable(commands, "player-name")));
    }

    [Fact]
    public void HelpTellsWhatACommandsArgumentsAndValueAre()
    {
        var commands = Create(out _);

        var output = Run(commands, "help speed");
        Assert.Equal(
            "speed [factor] [quality] - How fast the game runs: 1 is normal\n" +
            "  factor: float, 1 if it's left out\n" +
            "  quality: Quality (Low, Medium, High), High if it's left out",
            output);
        output = Run(commands, "help volume");
        Assert.Equal("volume [value] - How loud it is\n  value: float, optional\n  From 0 to 1\n  It's 0.5", output);
        output = Run(commands, "help enemy-count");
        Assert.Equal("enemy-count - The number of enemies\n  It's 3, and it can only be read", output);
    }

    [Fact]
    public void ADerivedClassAddsItsCommandsToThoseOfItsBaseClass()
    {
        var commands = new Commands();
        var fixture = new DerivedFixture();
        commands.Add(fixture);

        Assert.Equal("hello", ToNames(commands)[^1]);
        Assert.True(commands.TryGet("hello", out var hello));
        Assert.Equal("DerivedFixture", hello.Menu);
        _ = Run(commands, "load crate.glb");
        Assert.Equal("crate.glb", fixture.LoadedPath);
        var output = Run(commands, "hello");
        Assert.Equal("Hello.", output);
    }

    [Fact]
    public void VariablesAreShownWithoutGarbage()
    {
        var commands = Create(out _);
        var buffer = new char[64];

        ShowAll(commands, buffer);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            ShowAll(commands, buffer);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - start);
    }

    private static string Run(Commands commands, string line)
    {
        var result = commands.Run(line);
        Assert.False(result.IsProblem, result.Problem?.Message);
        return result.Output;
    }

    private static Commands Create(out Fixture fixture)
    {
        var commands = new Commands();
        fixture = new Fixture();
        commands.Add(fixture);
        return commands;
    }

    private static CommandVariable GetVariable(Commands commands, string name)
    {
        Assert.True(commands.TryGet(name, out var command));
        return Assert.IsType<CommandVariable>(command.Variable);
    }

    private static string Format(CommandVariable variable)
    {
        Span<char> text = stackalloc char[64];
        Assert.True(variable.TryFormat(text, out var length));
        return text[..length].ToString();
    }

    private static void ShowAll(Commands commands, char[] buffer)
    {
        foreach (var command in commands)
        {
            var variable = command.Variable;
            if (variable == null)
            {
                continue;
            }

            Assert.True(variable.TryFormat(buffer, out _));
            _ = variable.Kind switch
            {
                CommandVariableKind.Boolean => variable.GetBoolean() ? 1 : 0,
                CommandVariableKind.Number => variable.GetNumber(),
                CommandVariableKind.Choice => variable.GetChoice(),
                _ => 0
            };
        }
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

    private partial class Fixture
    {
        public string? LoadedPath { get; private set; }

        [GameCommand("Whether the game is paused", Menu = "Fixture/State")]
        public bool IsPaused { get; set; }

        [DeveloperCommand("The quality of shadows")]
        public Quality ShadowQuality { get; set; } = Quality.Medium;

        [DeveloperCommand("How loud it is", Minimum = 0, Maximum = 1, Step = 0.05)]
        public float Volume { get; set; } = 0.5f;

        [DeveloperCommand("The number of enemies")]
        public static int EnemyCount => 3;

        [DeveloperCommand("The player's name")]
        public string PlayerName { get; set; } = "Ada";

        [DeveloperCommand("Loads a model by its path in the cooked assets")]
        protected bool Load(string path)
        {
            LoadedPath = path;
            return path.EndsWith(".glb", StringComparison.Ordinal);
        }

        [DeveloperCommand("How fast the game runs: 1 is normal", Minimum = 0, Maximum = 4)]
        protected static string Speed(float factor = 1, Quality quality = Quality.High)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{factor} {quality}");
        }

        [GameCommand("Refuses")]
        protected static CommandResult Refuse()
        {
            return CommandProblem.NotPossible("Not now.");
        }

        [DeveloperCommand("Saves the game under a name")]
        protected static Result Save(string name)
        {
            return name == "full" ? new Error(ErrorCode.FileUnwritable, "The disk is full.") : Result.Success;
        }

        [DeveloperCommand("Counts the saves")]
        protected static Result<int> CountSaves(bool isFailing = false)
        {
            return isFailing ? new Error(ErrorCode.FileUnreadable, "The saves can't be read.") : 2;
        }
    }

    private sealed partial class DerivedFixture : Fixture
    {
        [GameCommand("Says hello")]
        private static string Hello()
        {
            return "Hello.";
        }
    }
}
