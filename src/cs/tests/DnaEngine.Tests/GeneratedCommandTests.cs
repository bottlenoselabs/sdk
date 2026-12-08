// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     What the commands do that the source generator makes of <see cref="DeveloperCommandAttribute" /> and
///     <see cref="GameCommandAttribute" />, in this project's own classes.
/// </summary>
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
            ["help", "is-paused", "shadow-quality", "volume", "enemy-count", "player-name", "load", "speed", "refuse"],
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

        Assert.True(commands.TryRun("load \"Models/Old crate.glb\"", out var output));
        Assert.Equal("true", output);
        Assert.Equal("Models/Old crate.glb", fixture.LoadedPath);
        Assert.True(commands.TryRun("speed", out output));
        Assert.Equal("1 High", output);
        Assert.True(commands.TryRun("speed 0.5 low", out output));
        Assert.Equal("0.5 Low", output);
    }

    [Theory]
    [InlineData("load", "load takes 1 argument: load <path>")]
    [InlineData("speed 9", "factor can't be 9: it's from 0 to 4.")]
    [InlineData("speed fast", "factor can't be 'fast': it's of type float.")]
    [InlineData("speed 1 1", "quality can't be '1': it's one of Low, Medium, High.")]
    [InlineData("is-paused maybe", "value can't be 'maybe': it's true or false.")]
    [InlineData("volume 2", "value can't be 2: it's from 0 to 1.")]
    [InlineData("enemy-count 4", "enemy-count takes no arguments: enemy-count")]
    [InlineData("refuse", "Not now.")]
    public void AWrongArgumentSaysWhy(string line, string error)
    {
        var commands = Create(out _);

        Assert.False(commands.TryRun(line, out var output));
        Assert.Equal(error, output);
    }

    [Fact]
    public void APropertyIsAVariable()
    {
        var commands = Create(out var fixture);

        // Its name alone shows it, and with a value sets it
        Assert.True(commands.TryRun("is-paused", out var output));
        Assert.Equal("false", output);
        Assert.True(commands.TryRun("is-paused on", out output));
        Assert.Equal("true", output);
        Assert.True(fixture.IsPaused);
        Assert.True(commands.TryRun("shadow-quality HIGH", out output));
        Assert.Equal("High", output);
        Assert.True(commands.TryRun("volume 0.25", out output));
        Assert.Equal("0.25", output);
        Assert.Equal(0.25f, fixture.Volume);
        Assert.True(commands.TryRun("player-name \"Grace Hopper\"", out output));
        Assert.Equal("Grace Hopper", output);

        // As the developer menu shows it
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

        Assert.True(commands.TryRun("help speed", out var output));
        Assert.Equal(
            "speed [factor] [quality] - How fast the game runs: 1 is normal\n" +
            "  factor: float, 1 if it's left out\n" +
            "  quality: Quality (Low, Medium, High), High if it's left out",
            output);
        Assert.True(commands.TryRun("help volume", out output));
        Assert.Equal("volume [value] - How loud it is\n  value: float, optional\n  From 0 to 1\n  It's 0.5", output);
        Assert.True(commands.TryRun("help enemy-count", out output));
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
        Assert.True(commands.TryRun("load crate.glb", out _));
        Assert.Equal("crate.glb", fixture.LoadedPath);
        Assert.True(commands.TryRun("hello", out var output));
        Assert.Equal("Hello.", output);
    }

    [Fact]
    public void VariablesAreShownWithoutGarbage()
    {
        // As the developer menu shows them each frame
        var commands = Create(out _);
        var buffer = new char[64];

        // Once for what .NET makes the first times. Then a collection, as one can be while a game runs, which takes what .NET keeps of a
        // type, such as an enum's names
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
        protected static void Refuse()
        {
            throw new InvalidOperationException("Not now.");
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
