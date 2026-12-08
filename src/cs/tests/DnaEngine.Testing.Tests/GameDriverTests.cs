// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class GameDriverTests
{
    private static readonly Rgba8U Blue = new(0, 0, 255, 255);
    private static readonly Rgba8U Red = new(255, 0, 0, 255);

    [Fact]
    public void AGameHasTheSameRandomNumbersInEachTest()
    {
        using var game = Games.StartTestGame();
        using var sameGame = Games.StartTestGame();
        var options = new GameDriverOptions { Arguments = ["renderer"], RandomSeed = 7 };
        using var otherGame = GameDriver.Start(Games.GetPath("DnaEngine.Testing.Tests.Game"), options);

        var random = game.SendCommand("random");
        Assert.StartsWith("0 ", random, StringComparison.Ordinal);
        Assert.Equal(random, sameGame.SendCommand("random"));
        Assert.StartsWith("7 ", otherGame.SendCommand("random"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheSameTimePassesInEachFrame()
    {
        using var game = Games.StartTestGame();
        Assert.Equal("0 0", game.SendCommand("time"));
        game.Step(30);
        Assert.Equal("30 0.5", game.SendCommand("time"));
        game.Step(TimeSpan.FromSeconds(1));
        Assert.Equal("90 1.5", game.SendCommand("time"));
    }

    [Theory]
    [InlineData("renderer")]
    [InlineData("surface")]
    [InlineData("gpu")]
    public void ScreenshotsHaveTheLastFrame(string drawing)
    {
        using var game = Games.StartTestGame(drawing);
        if (drawing != "surface")
        {
            // A surface is there from the start
            Assert.Throws<InvalidOperationException>(() => game.TakeScreenshot());
        }

        game.Step(3);
        var blue = game.TakeScreenshot();
        var window = Assert.Single(game.GetWindows());
        Assert.Equal((window.SizeInPixels.Width, window.SizeInPixels.Height), (blue.Width, blue.Height));
        Assert.Equal(Blue, blue.GetPixel(0, 0));
        Assert.Equal(Blue, blue.GetPixel(blue.Width - 1, blue.Height - 1));

        // Nothing changes until the next frame
        game.KeyDown(KeyboardKey.A);
        Assert.Equal(0, game.TakeScreenshot().CountDifferentPixels(blue));
        game.Step();
        var red = game.TakeScreenshot();
        Assert.Equal(Red, red.GetPixel(blue.Width / 2, blue.Height / 2));
        Assert.Equal(blue.Width * blue.Height, red.CountDifferentPixels(blue));
    }

    [Theory]
    [InlineData("renderer")]
    [InlineData("surface")]
    [InlineData("gpu")]
    public void WindowsCanBeResized(string drawing)
    {
        using var game = Games.StartTestGame(drawing);
        game.Step();
        game.ResizeWindow(200, 150);
        game.Step(2);

        var window = Assert.Single(game.GetWindows());
        Assert.Equal("Test game", window.Title);
        Assert.Equal((200, 150), (window.Size.Width, window.Size.Height));
        Assert.Contains("resized 200 150", game.SendCommand("events"), StringComparison.Ordinal);
        var image = game.TakeScreenshot();
        Assert.Equal((window.SizeInPixels.Width, window.SizeInPixels.Height), (image.Width, image.Height));
        Assert.Equal(Blue, image.GetPixel(image.Width - 1, image.Height - 1));
    }

    [Fact]
    public void AClosedWindowsTextureIsNotReleasedTwice()
    {
        using var game = Games.StartTestGame("gpu");
        for (var i = 0; i < 5; i++)
        {
            game.SendCommand("open-and-close-window");
            game.Step(2);
        }

        Assert.Equal(Blue, game.TakeScreenshot().GetPixel(0, 0));
    }

    [Fact]
    public void GamesAnswerTheirOwnCommands()
    {
        using var game = Games.StartTestGame();
        Assert.Equal("Héllo, wörld", game.SendCommand("echo", "Héllo, wörld"));
        Assert.Equal("echo takes 1 argument: echo <text>", Assert.Throws<InvalidOperationException>(() => game.SendCommand("echo")).Message);
        Assert.Equal("Not now.", Assert.Throws<InvalidOperationException>(() => game.SendCommand("refuse")).Message);
        Assert.Contains("'nothing'", Assert.Throws<InvalidOperationException>(() => game.SendCommand("nothing")).Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() =>
        {
            game.WindowId = 99;
            game.MoveMouse(1, 1);
        });
        // What went wrong doesn't get in the way of what comes next
        Assert.Equal("still here", game.SendCommand("echo", "still here"));
    }

    [Fact]
    public void ClosingTheWindowExits()
    {
        using var game = Games.StartTestGame();
        Assert.Throws<InvalidOperationException>(() => game.WaitForExit());
        game.CloseWindow();
        Assert.True(game.HasExited);
        Assert.Equal(0, game.WaitForExit());
        Assert.Throws<InvalidOperationException>(() => game.Step());
    }

    [Fact]
    public void WaitForExitHasTheExitCode()
    {
        using var game = Games.StartTestGame();
        game.SendCommand("exit", "3");
        SpinWait.SpinUntil(() => game.HasExited, TimeSpan.FromSeconds(10));
        Assert.Equal(3, game.WaitForExit());
    }

    [Fact]
    public void ACrashSaysWhatTheGameWrote()
    {
        using var game = Games.StartTestGame();
        var exception = Assert.Throws<InvalidOperationException>(() => game.SendCommand("crash"));
        Assert.Contains("exit code 7", exception.Message, StringComparison.Ordinal);
        Assert.Contains("This game crashes.", exception.Message, StringComparison.Ordinal);
        Assert.True(game.HasExited);
    }

    [Fact]
    public void AGameThatFailsToStartSaysWhy()
    {
        var path = Games.GetPath("DnaEngine.Testing.Tests.Game");
        var exception = Assert.Throws<InvalidOperationException>(() => GameDriver.Start(path, new GameDriverOptions { Arguments = ["renderer", "fail"] }));
        Assert.Contains("exit code 5", exception.Message, StringComparison.Ordinal);
        Assert.Contains("This game fails to start.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AGameThatHangsIsStopped()
    {
        using var game = Games.StartTestGame(timeout: TimeSpan.FromSeconds(5));
        Assert.Throws<TimeoutException>(() => game.SendCommand("hang"));
        Assert.True(game.HasExited);
    }

    [Fact]
    public void WaitingForWhatNeverHappensEnds()
    {
        using var game = Games.StartTestGame();
        Assert.Throws<TimeoutException>(() => game.StepUntil(() => false, TimeSpan.FromSeconds(0.5)));
        Assert.Equal("30 0.5", game.SendCommand("time"));
        Assert.Throws<TimeoutException>(() => game.WaitUntil(() => false, TimeSpan.FromSeconds(0.1)));
    }
}
