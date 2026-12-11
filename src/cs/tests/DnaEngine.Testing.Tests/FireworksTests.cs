// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class FireworksTests
{
    private const double HalfAFrameInMilliseconds = 1000.0 / 60 / 2;
    private const int MeasurementCount = 5;

    [Fact]
    public void ThousandsOfSparksTakeLessThanHalfAFrame()
    {
        using var game = Start();
        game.Step(TimeSpan.FromSeconds(4));
        game.Press(KeyboardKey.Space);
        game.StepUntil(() => GetNumber(game, "entities") > 8_000, TimeSpan.FromSeconds(5));
        game.Step(60);

        var milliseconds = GetNumber(game, "systems");
        var entityCount = GetNumber(game, "entities");
        Assert.True(milliseconds < HalfAFrameInMilliseconds, $"The systems took {milliseconds} ms a frame with {entityCount} entities.");
    }

    [Fact]
    public void FramesMakeNoGarbage()
    {
        using var game = StartWithEditor();
        game.Press(KeyboardKey.F1);
        game.Press(KeyboardKey.Space);
        game.Step(TimeSpan.FromSeconds(8));
        game.Click(480, 200);
        _ = game.SendCommand("garbage");

        var sizes = new List<string>(MeasurementCount);
        do
        {
            game.Step(120);
            sizes.Add(game.SendCommand("garbage"));
        }
        while (sizes[^1] != "0" && sizes.Count < MeasurementCount);

        Assert.True(sizes[^1] == "0", $"Bytes for each 120 frames: {string.Join(", ", sizes)}");
    }

    [Fact]
    public void TheSameClicksGiveTheSameSky()
    {
        using var first = Start();
        using var second = Start();
        foreach (var game in (GameDriver[])[first, second])
        {
            game.Step(30);
            game.Click(300, 150);
            game.Press(KeyboardKey.Space);
            game.Step(150);
        }

        Assert.Equal(first.SendCommand("entities"), second.SendCommand("entities"));
        Assert.Equal(0, first.TakeScreenshot().CountDifferentPixels(second.TakeScreenshot()));
    }

    [Fact]
    public void ClicksOnTheEditorDontLaunchRockets()
    {
        using var clicked = StartWithEditor();
        using var notClicked = StartWithEditor();
        foreach (var game in (GameDriver[])[clicked, notClicked])
        {
            game.Step(30);
            game.Press(KeyboardKey.F1);
            game.Step(2);
        }

        clicked.Click(700, 300);
        notClicked.MoveMouse(700, 300);
        notClicked.Step(3);
        clicked.Step(60);
        notClicked.Step(60);

        Assert.Equal(notClicked.SendCommand("entities"), clicked.SendCommand("entities"));
    }

    [Fact]
    public void EscapeQuits()
    {
        using var game = Start();
        game.KeyDown(KeyboardKey.Escape);
        game.Step();
        Assert.Equal(0, game.WaitForExit());
    }

    private static GameDriver Start()
    {
        return GameDriver.Start(Games.GetPath("Fireworks"));
    }

    private static GameDriver StartWithEditor()
    {
        var path = Games.GetPath("Fireworks");
        Assert.SkipUnless(Games.HasNativeLibrary(path, "dcimgui"), "Needs the native ImGui library: run ext/build-imgui.sh");
        return GameDriver.Start(path);
    }

    private static double GetNumber(GameDriver game, string command)
    {
        return double.Parse(game.SendCommand(command), CultureInfo.InvariantCulture);
    }
}
