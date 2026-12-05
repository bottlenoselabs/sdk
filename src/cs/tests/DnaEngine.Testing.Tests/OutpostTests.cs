// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     Outpost, whose user interface has each of the four types of game UI: the terminal's screen in the world, the HUD on the screen,
///     markers at places in the world, and the inventory's hologram.
/// </summary>
public sealed class OutpostTests
{
    [Fact]
    public void EachTypeOfUserInterfaceIsDrawn()
    {
        using var game = Start();

        var screenshot = game.TakeScreenshot();

        // The terminal's green screen, the HUD's red health bar and heart, and the reactor's amber marker and ring
        Assert.True(Count(screenshot, IsGreen) > 5000, $"{Count(screenshot, IsGreen)} green pixels");
        Assert.True(Count(screenshot, IsRed) > 500, $"{Count(screenshot, IsRed)} red pixels");
        Assert.True(Count(screenshot, IsAmber) > 500, $"{Count(screenshot, IsAmber)} amber pixels");
    }

    [Fact]
    public void TabOpensTheHologramWithTheFocusOnTheFirstSlot()
    {
        using var game = Start();
        var closed = game.TakeScreenshot();

        game.Press(KeyboardKey.Tab);
        game.Step(2);

        Assert.Equal("open", game.SendCommand("hologram"));
        Assert.Equal("MEDKIT", game.SendCommand("focused"));
        var open = game.TakeScreenshot();
        Assert.True(Count(open, IsCyan) > Count(closed, IsCyan) + 20000, $"{Count(closed, IsCyan)} cyan pixels, then {Count(open, IsCyan)}");
    }

    [Fact]
    public void ArrowKeysMoveTheFocusToTheClosestButtonThatWay()
    {
        using var game = Start();
        game.Press(KeyboardKey.Tab);
        game.Step(2);

        Assert.Equal("PULSE ROUNDS", PressAndGetFocused(game, KeyboardKey.Right));
        Assert.Equal("STASIS PACK", PressAndGetFocused(game, KeyboardKey.Down));
        Assert.Equal("EMPTY", PressAndGetFocused(game, KeyboardKey.Left));
        Assert.Equal("MEDKIT", PressAndGetFocused(game, KeyboardKey.Up));
        Assert.Equal("INVENTORY", PressAndGetFocused(game, KeyboardKey.Up));
        Assert.Equal("SKILLS", PressAndGetFocused(game, KeyboardKey.Right));
    }

    [Fact]
    public void EnterPressesTheFocusedButton()
    {
        using var game = Start();
        game.Press(KeyboardKey.Tab);
        game.Step(2);

        // A medkit heals 25
        game.Press(KeyboardKey.Return);
        game.Step(2);

        Assert.Equal("89", game.SendCommand("health"));
    }

    [Fact]
    public void EscapeClosesTheHologram()
    {
        using var game = Start();
        game.Press(KeyboardKey.Tab);
        game.Step(2);

        game.Press(KeyboardKey.Escape);
        game.Step(2);

        Assert.Equal("closed", game.SendCommand("hologram"));
        Assert.False(game.HasExited);
    }

    [Fact]
    public void ClickingWhileLookingAtTheTerminalsButtonPressesIt()
    {
        using var game = Start();
        LookAtVentButton(game);

        // Without moving the mouse, which would look away
        game.MouseDown();
        game.Step();
        game.MouseUp();
        game.Step();

        Assert.Equal("1", game.SendCommand("vents"));
        Assert.Equal("VENT COOLANT", game.SendCommand("focused"));
    }

    [Fact]
    public void WWalksTheWayThePlayerLooks()
    {
        using var game = Start();
        var start = GetPosition(game);

        Walk(game, KeyboardKey.W, 30);

        // Half a second at 3 meters a second, along -z
        var end = GetPosition(game);
        Assert.Equal(start.X, end.X, 0.01f);
        Assert.Equal(start.Y - 1.5f, end.Y, 0.1f);
    }

    [Fact]
    public void WallsStopThePlayer()
    {
        using var game = Start();

        // Long enough to cross the room twice
        Walk(game, KeyboardKey.D, 300);

        // The right wall is at x = 6, and the player is 0.3 across
        Assert.Equal(5.7f, GetPosition(game).X, 0.01f);
    }

    [Fact]
    public void MovingTheMouseLooksAround()
    {
        using var game = Start();
        var start = GetLook(game);

        game.MoveMouseBy(100, -50);
        game.Step();
        var turned = GetLook(game);

        // To the right, and up
        Assert.True(turned.X > start.X + 0.3f, $"{start} to {turned}");
        Assert.True(turned.Y > start.Y + 0.1f, $"{start} to {turned}");
    }

    [Fact]
    public void TheCursorIsTheOutposts()
    {
        using var game = Start();

        Assert.Equal("pointer", game.SendCommand("cursor"));
    }

    [Fact]
    public void AltShowsAPointerThatClicksWhereItIsUntilItsPressedAgain()
    {
        using var game = Start();
        game.Press(KeyboardKey.LeftAlt);
        game.Step(2);
        var start = GetLook(game);
        var position = game.SendCommand("vent-button").Split(' ').Select(value => float.Parse(value, CultureInfo.InvariantCulture)).ToArray();

        game.Click(position[0], position[1]);
        var lookWithPointer = GetLook(game);
        game.Press(KeyboardKey.LeftAlt);
        game.Step(2);
        game.MoveMouseBy(100, 0);
        game.Step();

        Assert.Equal(start, lookWithPointer);
        Assert.Equal("1", game.SendCommand("vents"));
        Assert.True(GetLook(game).X > start.X + 0.3f, $"{start} to {GetLook(game)}");
    }

    [Fact]
    public void ThePauseMenuHasAPointerInstead()
    {
        using var game = Start();
        game.Press(KeyboardKey.Escape);
        game.Step(2);
        var start = GetLook(game);

        game.MoveMouseBy(100, -50);
        game.Step();

        Assert.Equal(start, GetLook(game));
    }

    [Fact]
    public void TheMouseStillLooksAroundWhileTheHologramIsOpen()
    {
        using var game = Start();
        game.Press(KeyboardKey.Tab);
        game.Step(2);
        var start = GetLook(game);

        game.MoveMouseBy(100, -50);
        game.Step();

        Assert.True(GetLook(game).X > start.X + 0.3f, $"{start} to {GetLook(game)}");
        Assert.Equal("MEDKIT", game.SendCommand("focused"));
    }

    [Fact]
    public void QAndESwitchTheHologramsTabsInsteadOfTurning()
    {
        using var game = Start();
        game.Press(KeyboardKey.Tab);
        game.Step(2);
        var start = GetLook(game);

        game.Press(KeyboardKey.E);
        game.Step(2);
        var afterE = game.SendCommand("focused");
        game.Press(KeyboardKey.Q);
        game.Step(2);

        Assert.Equal("VITALITY", afterE);
        Assert.Equal("MEDKIT", game.SendCommand("focused"));
        Assert.Equal(start, GetLook(game));
    }

    [Fact]
    public void TheHologramStaysWhereItIsUntilThePlayerTurnsAway()
    {
        using var game = Start();
        game.Press(KeyboardKey.Tab);
        game.Step(2);
        var start = GetHologramYaw(game);

        // About 0.2 radians: looking past it
        game.MoveMouseBy(50, 0);
        game.Step(10);
        var afterLookingPast = GetHologramYaw(game);

        // About 1.2 radians: turned away, so it follows
        game.MoveMouseBy(250, 0);
        game.Step(90);

        Assert.Equal(start, afterLookingPast);
        Assert.True(MathF.Abs(GetHologramYaw(game) - GetLook(game).X) < 0.05f, $"{GetHologramYaw(game)} and {GetLook(game).X}");
    }

    [Fact]
    public void ThePlayerWalksWhileTheHologramIsOpen()
    {
        using var game = Start();
        game.Press(KeyboardKey.Tab);
        game.Step(2);
        var start = GetPosition(game);

        Walk(game, KeyboardKey.W, 30);

        Assert.True(GetPosition(game).Y < start.Y - 1, $"{start} to {GetPosition(game)}");
    }

    [Fact]
    public void EscapePausesTheGameAndEscapeResumesIt()
    {
        using var game = Start();

        game.Press(KeyboardKey.Escape);
        game.Step(2);
        var focused = game.SendCommand("focused");
        game.Press(KeyboardKey.Escape);
        game.Step(2);

        Assert.Equal("RESUME", focused);
        Assert.Equal("closed", game.SendCommand("pause"));
        Assert.False(game.HasExited);
    }

    [Fact]
    public void ThePlayerStandsStillWhileTheGameIsPaused()
    {
        using var game = Start();
        game.Press(KeyboardKey.Escape);
        game.Step(2);
        var start = GetPosition(game);

        Walk(game, KeyboardKey.W, 30);

        Assert.Equal("open", game.SendCommand("pause"));
        Assert.Equal(start, GetPosition(game));
    }

    [Fact]
    public void QuitInThePauseMenuExits()
    {
        using var game = Start();
        game.Press(KeyboardKey.Escape);
        game.Step(2);

        game.Press(KeyboardKey.Down);
        game.Step();
        game.Press(KeyboardKey.Down);
        game.Step();
        game.Press(KeyboardKey.Down);
        game.Step();
        var focused = game.SendCommand("focused");
        // Only down: the game exits before the key would be up
        game.KeyDown(KeyboardKey.Return);
        game.WaitUntil(() => game.HasExited, TimeSpan.FromSeconds(10));

        Assert.Equal("QUIT", focused);
    }

    [Fact]
    public void TheHudHidesWhenNothingChanges()
    {
        using var game = Start();
        var before = Count(game.TakeScreenshot(), IsRed);

        game.Step(TimeSpan.FromSeconds(5));
        var after = Count(game.TakeScreenshot(), IsRed);

        Assert.True(after < before / 4, $"{before} red pixels, then {after}");
    }

    [Fact]
    public void TheClassicHudShowsEverythingAllTheTime()
    {
        using var game = Start();
        SetClassicHud(game);

        game.Step(TimeSpan.FromSeconds(5));
        var screenshot = game.TakeScreenshot();

        Assert.True(Count(screenshot, IsRed) > 500, $"{Count(screenshot, IsRed)} red pixels");
    }

    [Fact]
    public void TheScreensEdgesGoRedWhenThePlayerIsHurt()
    {
        using var game = Start();
        var before = CountAtRightEdge(game.TakeScreenshot(), IsRed);

        game.SendCommand("hurt", "30");
        game.Step(2);
        var after = CountAtRightEdge(game.TakeScreenshot(), IsRed);

        Assert.Equal(0, before);
        Assert.True(after > 1000, $"{after} red pixels at the right edge");
    }

    [Fact]
    public void TheScreensEdgesStayClearWithScreenEffectsOff()
    {
        using var game = Start();
        game.Press(KeyboardKey.Escape);
        game.Step(2);
        game.Press(KeyboardKey.Down);
        game.Step();
        game.Press(KeyboardKey.Return);
        game.Step();
        game.Press(KeyboardKey.Escape);
        game.Step(2);

        game.SendCommand("hurt", "30");
        game.Step(2);

        Assert.Equal(0, CountAtRightEdge(game.TakeScreenshot(), IsRed));
    }

    [Fact]
    public void TheTerminalIsOutOfReachFromAfar()
    {
        using var game = Start();

        Walk(game, KeyboardKey.S, 30);

        Assert.Equal("none", game.SendCommand("vent-button"));
    }

    [Fact]
    public void FramesMakeNoGarbage()
    {
        // With every panel, as the hologram is open, and texts that change, as the reactor gets hotter
        using var game = Start();
        game.Press(KeyboardKey.Tab);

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

    private static string PressAndGetFocused(GameDriver game, KeyboardKey key)
    {
        game.Press(key);
        game.Step(2);
        return game.SendCommand("focused");
    }

    private static void Walk(
        GameDriver game,
        KeyboardKey key,
        int frameCount)
    {
        game.KeyDown(key);
        game.Step(frameCount);
        game.KeyUp(key);
        game.Step();
    }

    // Where the player stands: x, and z as y
    private static Vector2 GetPosition(GameDriver game)
    {
        var values = game.SendCommand("position").Split(' ').Select(value => float.Parse(value, CultureInfo.InvariantCulture)).ToArray();
        return new Vector2(values[0], values[1]);
    }

    // Turns until the terminal's button is in the middle of the window, where the mouse points while it looks around
    private static void LookAtVentButton(GameDriver game)
    {
        var middle = new Vector2(640, 360);

        // The mouse turns about 0.004 radians a pixel, and the window shows about 0.0015 radians a pixel in its middle
        const float mousePerWindowPixel = 0.36f;
        for (var i = 0; i < 8; i++)
        {
            var values = game.SendCommand("vent-button").Split(' ').Select(value => float.Parse(value, CultureInfo.InvariantCulture)).ToArray();
            var offset = new Vector2(values[0], values[1]) - middle;
            if (offset.Length() < 4)
            {
                return;
            }

            game.MoveMouseBy(offset.X * mousePerWindowPixel, offset.Y * mousePerWindowPixel);
            game.Step();
        }
    }

    private static float GetHologramYaw(GameDriver game)
    {
        return float.Parse(game.SendCommand("hologram-yaw"), CultureInfo.InvariantCulture);
    }

    // How far the player has turned to the right, and looks up, in radians
    private static Vector2 GetLook(GameDriver game)
    {
        var parts = game.SendCommand("look").Split(' ');
        return new Vector2(float.Parse(parts[0], CultureInfo.InvariantCulture), float.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    private static long GetAllocated(GameDriver game)
    {
        return long.Parse(game.SendCommand("allocated"), CultureInfo.InvariantCulture);
    }

    // Classic HUD, the third button of the pause menu
    private static void SetClassicHud(GameDriver game)
    {
        game.Press(KeyboardKey.Escape);
        game.Step(2);
        game.Press(KeyboardKey.Down);
        game.Step();
        game.Press(KeyboardKey.Down);
        game.Step();
        game.Press(KeyboardKey.Return);
        game.Step();
        game.Press(KeyboardKey.Escape);
        game.Step(2);
    }

    // The top half of the screen's right edge, where only the screen effects are red
    private static int CountAtRightEdge(GameImage image, Func<Rgba8U, bool> isColor)
    {
        var count = 0;
        for (var y = 0; y < image.Height / 2; y++)
        {
            for (var x = image.Width - 40; x < image.Width; x++)
            {
                if (isColor(image.GetPixel(x, y)))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static int Count(GameImage image, Func<Rgba8U, bool> isColor)
    {
        var count = 0;
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                if (isColor(image.GetPixel(x, y)))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static bool IsGreen(Rgba8U pixel)
    {
        return pixel.G > 150 && pixel.R < pixel.G / 2 && pixel.B < pixel.G * 3 / 4;
    }

    private static bool IsRed(Rgba8U pixel)
    {
        return pixel.R > 150 && pixel.G < pixel.R / 3 && pixel.B < pixel.R / 3;
    }

    private static bool IsAmber(Rgba8U pixel)
    {
        return pixel.R > 150 && pixel.G > pixel.R / 2 && pixel.G < pixel.R * 7 / 8 && pixel.B < pixel.R / 3;
    }

    private static bool IsCyan(Rgba8U pixel)
    {
        return pixel.B > 60 && pixel.G > pixel.R * 3 / 2 && pixel.B > pixel.R * 3 / 2;
    }
}
