// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     The developer menu, in Outpost: its pages of the game's commands, and its console.
/// </summary>
public sealed class DeveloperMenuTests
{
    [Fact]
    public void TheKeyUnderEscapeOpensAndClosesIt()
    {
        using var game = Start();
        var closed = game.TakeScreenshot();

        game.Press(KeyboardKey.Grave);
        game.Step(2);

        Assert.Equal("first page", game.SendCommand("developer-menu"));
        var open = game.TakeScreenshot();
        Assert.True(CountDifferent(closed, open) > 20000, $"{CountDifferent(closed, open)} pixels changed");

        game.Press(KeyboardKey.Grave);
        game.Step(2);

        Assert.Equal("closed", game.SendCommand("developer-menu"));
    }

    [Fact]
    public void EnterOpensAPageAndEscapeGoesBack()
    {
        using var game = StartWithMenu();

        // The game's page, then its settings', then the console
        game.Press(KeyboardKey.Down);
        game.Step(2);
        game.Press(KeyboardKey.Return);
        game.Step(2);

        Assert.Equal("Settings", game.SendCommand("developer-menu"));
        game.Press(KeyboardKey.Escape);
        game.Step(2);
        Assert.Equal("first page", game.SendCommand("developer-menu"));
        game.Press(KeyboardKey.Escape);
        game.Step(2);
        Assert.Equal("closed", game.SendCommand("developer-menu"));
    }

    [Fact]
    public void EnterAndTheArrowsChangeAVariable()
    {
        using var game = StartWithMenu();
        game.Press(KeyboardKey.Down);
        game.Step(2);
        game.Press(KeyboardKey.Return);
        game.Step(2);

        // screen-effects, which is on
        game.Press(KeyboardKey.Return);
        game.Step(2);
        Assert.Equal("false", game.SendCommand("screen-effects"));
        game.Press(KeyboardKey.Right);
        game.Step(2);
        Assert.Equal("true", game.SendCommand("screen-effects"));
    }

    [Fact]
    public void EnterOnACommandWithArgumentsTypesItInTheConsole()
    {
        using var game = StartWithMenu();
        var health = GetHealth(game);
        game.Press(KeyboardKey.Return);
        game.Step(2);
        Assert.Equal("Game", game.SendCommand("developer-menu"));

        // hurt, after the game's variables
        for (var i = 0; i < 9; i++)
        {
            game.Press(KeyboardKey.Down);
        }

        game.Press(KeyboardKey.Return);
        game.Step(2);
        Assert.Equal("console", game.SendCommand("developer-menu"));
        game.TypeText("5");
        game.Press(KeyboardKey.Return);
        game.Step(2);

        Assert.Equal(health - 5, GetHealth(game));
    }

    [Fact]
    public void TheArrowsChangeANumberAndEnterTypesIt()
    {
        using var game = StartWithMenu();
        game.Press(KeyboardKey.Return);
        game.Step(2);

        // stick-look-speed, 2.5, after the variables that can only be read
        for (var i = 0; i < 8; i++)
        {
            game.Press(KeyboardKey.Down);
        }

        game.Press(KeyboardKey.Right);
        game.Step(2);
        Assert.Equal("3", game.SendCommand("stick-look-speed"));
        game.Press(KeyboardKey.Left);
        game.Press(KeyboardKey.Left);
        game.Step(2);
        Assert.Equal("2", game.SendCommand("stick-look-speed"));

        // The console has it with its value, to type another
        game.Press(KeyboardKey.Return);
        game.Step(2);
        Assert.Equal("console", game.SendCommand("developer-menu"));
        game.Press(KeyboardKey.Backspace);
        game.TypeText("4.5");
        game.Press(KeyboardKey.Return);
        game.Step(2);

        Assert.Equal("4.5", game.SendCommand("stick-look-speed"));
    }

    [Fact]
    public void TheConsoleRunsWhatsTyped()
    {
        using var game = StartWithConsole();
        var health = GetHealth(game);

        game.TypeText("hurt 10");
        game.Press(KeyboardKey.Return);
        game.Step(2);

        Assert.Equal(health - 10, GetHealth(game));
    }

    [Fact]
    public void TabCompletesANameAndUpRunsTheLineAgain()
    {
        using var game = StartWithConsole();
        var health = GetHealth(game);

        game.TypeText("hu");
        game.Press(KeyboardKey.Tab);
        game.TypeText("5");
        game.Press(KeyboardKey.Return);
        game.Press(KeyboardKey.Up);
        game.Press(KeyboardKey.Return);
        game.Step(2);

        Assert.Equal(health - 10, GetHealth(game));
    }

    [Fact]
    public void WhileItsOpenTheGameDoesntGetTheKeys()
    {
        using var game = StartWithMenu();
        var position = game.SendCommand("position");

        game.KeyDown(KeyboardKey.W);
        game.Step(30);
        game.KeyUp(KeyboardKey.W);
        game.Press(KeyboardKey.Tab);
        game.Step(2);

        Assert.Equal(position, game.SendCommand("position"));
        Assert.Equal("closed", game.SendCommand("hologram"));
    }

    [Fact]
    public void FramesMakeNoGarbageWithItOpen()
    {
        // At the game's page, whose values change, and then at the console, with messages
        using var game = StartWithMenu();
        game.Press(KeyboardKey.Return);
        game.Step(2);
        AssertNoGarbage(game);

        game.Press(KeyboardKey.Escape);
        game.Press(KeyboardKey.End);
        game.Press(KeyboardKey.Return);
        game.Step(2);
        game.TypeText("help");
        game.Press(KeyboardKey.Return);
        Assert.Equal("console", game.SendCommand("developer-menu"));
        AssertNoGarbage(game);
    }

    private static void AssertNoGarbage(GameDriver game)
    {
        // With .NET's own once, such as for what it compiles while the game runs: that's over at some point, and garbage of each frame isn't
        var sizes = new List<long>();
        do
        {
            var start = GetAllocated(game);
            game.Step(100);
            sizes.Add(GetAllocated(game) - start);
        }
        while (sizes[^1] >= 100 && sizes.Count < 60);

        // Less than a byte a frame: what's left is of the commands that ask for it
        Assert.True(sizes[^1] < 100, $"Bytes for each 100 frames: {string.Join(", ", sizes)}");
    }

    private static GameDriver Start()
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("Outpost");
        Assert.SkipUnless(Games.HasNativeLibrary(path, "SDL3_ttf"), "Needs the native SDL_ttf library: run ext/build-ttf.sh");
        Games.CookOutpost();
        var game = GameDriver.Start(path);
        game.Step(2);
        return game;
    }

    private static GameDriver StartWithMenu()
    {
        var game = Start();
        game.Press(KeyboardKey.Grave);
        game.Step(2);
        return game;
    }

    // The console is the first page's last line
    private static GameDriver StartWithConsole()
    {
        var game = StartWithMenu();
        game.Press(KeyboardKey.End);
        game.Press(KeyboardKey.Return);
        game.Step(2);
        Assert.Equal("console", game.SendCommand("developer-menu"));
        return game;
    }

    private static int GetHealth(GameDriver game)
    {
        return int.Parse(game.SendCommand("health"), CultureInfo.InvariantCulture);
    }

    private static long GetAllocated(GameDriver game)
    {
        return long.Parse(game.SendCommand("allocated"), CultureInfo.InvariantCulture);
    }

    private static int CountDifferent(GameImage before, GameImage after)
    {
        var count = 0;
        for (var y = 0; y < before.Height; y++)
        {
            for (var x = 0; x < before.Width; x++)
            {
                if (before.GetPixel(x, y) != after.GetPixel(x, y))
                {
                    count++;
                }
            }
        }

        return count;
    }
}
