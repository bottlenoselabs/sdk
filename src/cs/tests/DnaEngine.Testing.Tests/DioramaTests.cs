// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     Diorama, with the editor over it. Its windows are always in the same places in a test, so these know where to click: take a screenshot
///     to find them again when they change.
/// </summary>
public sealed class DioramaTests
{
    private static readonly Vector2 Pause = new(34, 99);
    private static readonly Vector2 LevelsOfDetail = new(34, 253);
    private static readonly Vector2 OpenViewer = new(523, 190);
    private static readonly Vector2 PlayInViewer = new(529, 263);

    [Fact]
    public void PauseStopsTheAnimation()
    {
        using var game = Start();
        var start = game.SendCommand("time");
        game.Step(10);
        var time = game.SendCommand("time");
        Assert.NotEqual(start, time);

        Click(game, Pause);
        time = game.SendCommand("time");
        game.Step(10);
        Assert.Equal(time, game.SendCommand("time"));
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
        var time = game.SendCommand("time");
        game.Step(10);
        Assert.Equal(time, game.SendCommand("time"));

        game.Press(KeyboardKey.F1);
        game.Step(2);
        Assert.NotEqual(game.TakeScreenshot().GetPixel(0, 0), game.TakeScreenshot().GetPixel(40, 280));
    }

    [Fact]
    public void DraggingInTheViewerOnlyTurnsItsModel()
    {
        using var game = Start();
        Click(game, Pause);
        Click(game, OpenViewer);
        game.Step(5);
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

    [Fact]
    public void DraggingNextToTheToolsTurnsTheCamera()
    {
        using var game = Start();
        Click(game, Pause);
        var start = GetCamera(game);
        var before = game.TakeScreenshot();

        game.MoveMouse(640, 400);
        game.Step(2);
        game.MouseDown();
        game.MoveMouse(740, 400);
        game.Step(2);
        // The model follows the mouse to the right, so the camera goes to the left around it, as far from it as before
        var turned = GetCamera(game);
        Assert.True(Vector3.Cross(start, turned).Y < -1);
        Assert.Equal(start.Length(), turned.Length(), 0.01f);
        Assert.InRange(game.TakeScreenshot().CountDifferentPixels(before, tolerance: 8), 1000, int.MaxValue);

        // Over the tools too, once it began next to them. And back again, whichever way it went
        game.MoveMouse(1100, 100);
        game.Step(2);
        Assert.NotEqual(turned, GetCamera(game));
        game.MoveMouse(640, 400);
        game.Step(2);
        Assert.Equal(start, GetCamera(game));
        game.MouseUp();
        game.MoveMouse(740, 400);
        game.Step(2);
        Assert.Equal(start, GetCamera(game));
    }

    [Fact]
    public void OnlyTheMouseNextToTheToolsMovesTheCamera()
    {
        using var game = Start();
        var start = GetCamera(game);
        game.Drag(new Vector2(1100, 420), new Vector2(1000, 600));
        game.Scroll(1);
        game.Step(2);
        Assert.Equal(start, GetCamera(game));

        game.MoveMouse(640, 640);
        game.Step(2);
        game.Scroll(1);
        game.Step(2);
        Assert.Equal(start.Length() * 0.9f, GetCamera(game).Length(), 0.01f);
    }

    [Fact]
    public void ShowsTheModelThatItIsGiven()
    {
        using var game = Start("--model", "Models/Diorama.glb");
        Assert.Equal("Models/Diorama.glb", game.SendCommand("model"));
        Assert.True(int.Parse(game.SendCommand("triangles"), CultureInfo.InvariantCulture) > 0);
        Assert.True(int.Parse(game.SendCommand("vertices"), CultureInfo.InvariantCulture) > 0);
    }

    [Fact]
    public void FarAwayItDrawsFewerTriangles()
    {
        // The glass dome has levels of detail, which Assetyard made
        using var game = Start();
        var all = GetCount(game, "triangles");
        var near = GetCount(game, "drawn");
        Assert.InRange(near, 1, all);

        // As far away as the camera goes
        game.MoveMouse(640, 640);
        game.Step(2);
        game.Scroll(-20);
        game.Step(2);
        var far = GetCount(game, "drawn");
        Assert.True(far < near, $"{far} triangles are drawn far away, and {near} near");

        // Without levels of detail, all of them
        Click(game, LevelsOfDetail);
        game.Step(2);
        Assert.Equal(all, GetCount(game, "drawn"));
    }

    [Fact]
    public void FramesMakeNoGarbage()
    {
        using var game = Start();
        Click(game, OpenViewer);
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

    [Fact]
    public void MeasuresTheMemoryOnTheGpu()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only measured on macOS");
        using var game = Start();
        game.Step(30);
        // The depth texture alone has 4 bytes for each of the window's pixels
        var depthSize = 1280 * 720 * 4 / 1_000_000f;
        Assert.InRange(float.Parse(game.SendCommand("vram"), CultureInfo.InvariantCulture), depthSize, 1000);
    }

    [Fact]
    public void AWindowKeepsItsSizeForTheNextRun()
    {
        var folder = Directory.CreateTempSubdirectory("diorama-");
        try
        {
            var path = Path.Combine(folder.FullName, "Tools.ini");
            var firstSize = RunAndGetPerformanceSize(path, _ => { });
            var size = RunAndGetPerformanceSize(path, game => game.Drag(new Vector2(1260, 550), new Vector2(1270, 580)));
            Assert.NotEqual(firstSize, size);
            Assert.Equal(size, RunAndGetPerformanceSize(path, _ => { }));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void AModelThatCannotBeLoadedLeavesThePreviousOne()
    {
        using var game = Start();
        var exception = Assert.Throws<InvalidOperationException>(() => game.SendCommand("load", "Models/None.glb"));
        Assert.Equal("Models/None.glb couldn't be loaded, so the model stays.", exception.Message);
        game.Step(5);
        Assert.Equal("Models/Diorama.glb", game.SendCommand("model"));
        Assert.Equal(string.Empty, game.SendCommand("load", "Models/Diorama.glb"));
        game.Step(5);
    }

    [Fact]
    public void ShowsModelsFromOutsideOfTheAssets()
    {
        var folder = Directory.CreateTempSubdirectory("diorama-");
        try
        {
            var path = Path.Combine(folder.FullName, "Héllo.glb");
            var otherPath = Path.Combine(folder.FullName, "Other.glb");
            var cookedPath = Path.Combine(Games.RepositoryPath, "src/cs/games/Diorama/Assets/Cooked/Models/Diorama.glb");
            Games.SkipWithoutGpu();
            Assert.SkipUnless(File.Exists(cookedPath), "Needs Diorama's assets");
            File.Copy(cookedPath, path);
            File.Copy(cookedPath, otherPath);
            using var game = Start("--model", path);
            Assert.Equal(path, game.SendCommand("model"));

            game.SendCommand("drop", otherPath);
            game.Step(2);
            Assert.Equal(otherPath, game.SendCommand("model"));

            // One of its own keeps its short path, which hot reload knows it by
            game.SendCommand("drop", cookedPath);
            game.Step(2);
            Assert.Equal("Models/Diorama.glb", game.SendCommand("model"));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static GameDriver Start(params string[] arguments)
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("Diorama");
        Assert.SkipUnless(Games.HasNativeLibrary(path, "dcimgui"), "Needs the native ImGui library: run ext/build-imgui.sh");
        Assert.SkipUnless(
            File.Exists(Path.Combine(Games.RepositoryPath, "src/cs/games/Diorama/Assets/Cooked/Models/Diorama.glb")),
            "Needs Diorama's assets: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Diorama");

        // Without hot reload the editor doesn't cook either: several tests at once would, into the same folder
        var game = GameDriver.Start(path, new GameDriverOptions { Arguments = ["--no-hot-reload", .. arguments] });
        // ImGui needs a few frames to place its windows
        game.Step(5);
        return game;
    }

    private static void Click(GameDriver game, Vector2 position)
    {
        game.Click(position.X, position.Y);
    }

    private static string RunAndGetPerformanceSize(string settingsPath, Action<GameDriver> play)
    {
        using var game = Start("--settings", settingsPath);
        play(game);
        game.Step(2);
        game.CloseWindow();
        Assert.Equal(0, game.WaitForExit());
        return File.ReadLines(settingsPath).SkipWhile(line => line != "[Window][Performance]").First(line => line.StartsWith("Size=", StringComparison.Ordinal));
    }

    private static int GetCount(GameDriver game, string name)
    {
        return int.Parse(game.SendCommand(name), CultureInfo.InvariantCulture);
    }

    private static long GetAllocated(GameDriver game)
    {
        return long.Parse(game.SendCommand("allocated"), CultureInfo.InvariantCulture);
    }

    private static Vector3 GetCamera(GameDriver game)
    {
        var numbers = game.SendCommand("camera").Split(' ').Select(number => float.Parse(number, CultureInfo.InvariantCulture)).ToArray();
        return new Vector3(numbers);
    }

    private static GameImage CropViewer(GameImage image)
    {
        return image.Crop(520, 320, 400, 250);
    }
}
