// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.SDL.Testing.Tests;

/// <summary>
///     Diorama, with the editor over it. Its windows are always in the same places in a test, so these know where to click: take a screenshot
///     to find them again when they change.
/// </summary>
public sealed class DioramaTests
{
    private static readonly Vector2 Pause = new(34, 93);
    private static readonly Vector2 PlayInViewer = new(529, 263);

    [Fact]
    public void PauseStopsTheModel()
    {
        using var game = Start();
        var start = game.SendCommand("angle");
        game.Step(10);
        var angle = game.SendCommand("angle");
        Assert.NotEqual(start, angle);

        Click(game, Pause);
        angle = game.SendCommand("angle");
        game.Step(10);
        Assert.Equal(angle, game.SendCommand("angle"));
    }

    [Fact]
    public void F1HidesTheEditor()
    {
        using var game = Start();
        Click(game, Pause);
        var shown = game.TakeScreenshot();

        game.Press(KeyboardKey.F1);
        var hidden = game.TakeScreenshot();
        // The sky is behind the corner of the first window
        Assert.Equal(hidden.GetPixel(0, 0), hidden.GetPixel(40, 280));
        Assert.NotEqual(shown.GetPixel(0, 0), shown.GetPixel(40, 280));

        // Hidden tools don't take clicks: it stays paused
        Click(game, Pause);
        var angle = game.SendCommand("angle");
        game.Step(10);
        Assert.Equal(angle, game.SendCommand("angle"));

        game.Press(KeyboardKey.F1);
        game.Step(2);
        Assert.NotEqual(game.TakeScreenshot().GetPixel(0, 0), game.TakeScreenshot().GetPixel(40, 280));
    }

    [Fact]
    public void DraggingInTheViewerOnlyTurnsItsModel()
    {
        using var game = Start();
        Click(game, Pause);
        Click(game, PlayInViewer);
        game.MoveMouse(720, 540);
        game.Step(2);
        var before = game.TakeScreenshot();
        game.Step(10);
        Assert.Equal(0, CropViewer(game.TakeScreenshot()).CountDifferentPixels(CropViewer(before)));

        game.Drag(new Vector2(720, 540), new Vector2(820, 540));
        game.MoveMouse(720, 540);
        game.Step(2);
        var after = game.TakeScreenshot();
        Assert.InRange(CropViewer(after).CountDifferentPixels(CropViewer(before), tolerance: 8), 1000, int.MaxValue);
        // Between the windows, where the game's own model is
        Assert.Equal(0, after.Crop(352, 180, 156, 130).CountDifferentPixels(before.Crop(352, 180, 156, 130)));
    }

    private static GameDriver Start()
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("Diorama");
        Assert.SkipUnless(Games.HasNativeLibrary(path, "dcimgui"), "Needs the native ImGui library: run ext/build-imgui.sh");
        Assert.SkipUnless(
            File.Exists(Path.Combine(Games.RepositoryPath, "src/cs/games/Diorama/Assets/Cooked/Models/Diorama.glb")),
            "Needs Diorama's assets: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Diorama");

        // Without hot reload the editor doesn't cook either: several tests at once would, into the same folder
        var game = GameDriver.Start(path, new GameDriverOptions { Arguments = ["--no-hot-reload"] });
        // ImGui needs a few frames to place its windows
        game.Step(5);
        return game;
    }

    private static void Click(GameDriver game, Vector2 position)
    {
        game.Click(position.X, position.Y);
    }

    private static GameImage CropViewer(GameImage image)
    {
        return image.Crop(520, 320, 400, 250);
    }
}
