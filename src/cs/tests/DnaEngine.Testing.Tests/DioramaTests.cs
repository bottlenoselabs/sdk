// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class DioramaTests
{
    private static readonly Vector2 Pause = new(34, 99);
    private static readonly Vector2 LevelsOfDetail = new(34, 253);
    private static readonly Vector2 Culling = new(34, 276);
    private static readonly Vector2 OpenViewer = new(523, 190);
    private static readonly Vector2 PlayInViewer = new(529, 263);
    private static readonly Vector2 OpenEntities = new(523, 220);
    private static readonly (int X, int Y) Grass = (520, 420);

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
        Assert.Equal(hidden.GetPixel(0, 0), hidden.GetPixel(40, 280));
        Assert.NotEqual(shown.GetPixel(0, 0), shown.GetPixel(40, 280));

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
        var turned = GetCamera(game);
        Assert.True(Vector3.Cross(start, turned).Y < -1);
        Assert.Equal(start.Length(), turned.Length(), 0.01f);
        Assert.InRange(game.TakeScreenshot().CountDifferentPixels(before, tolerance: 8), 1000, int.MaxValue);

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
    public void TheSunIsAnEntityThatLightsTheModel()
    {
        using var game = Start();
        Click(game, Pause);
        game.Press(KeyboardKey.F1);
        game.Step(2);
        var lit = game.TakeScreenshot();
        var brightness = game.SendCommand("sun");
        Assert.Equal(1.6f, float.Parse(brightness, CultureInfo.InvariantCulture), 0.001f);

        game.SendCommand("sun", "0");
        game.Step(2);
        var unlit = game.TakeScreenshot();
        Assert.Equal(lit.GetPixel(0, 0), unlit.GetPixel(0, 0));
        var litGrass = lit.GetPixel(Grass.X, Grass.Y);
        var unlitGrass = unlit.GetPixel(Grass.X, Grass.Y);
        Assert.NotEqual(lit.GetPixel(0, 0), litGrass);
        Assert.True(unlitGrass.R > 0 && unlitGrass.G > 0 && unlitGrass.B > 0, $"Without the sun, the sky still lights the grass, and it's {unlitGrass}");
        Assert.True(
            unlitGrass.R < litGrass.R - 20 && unlitGrass.G < litGrass.G - 20,
            $"The grass is {litGrass} with the sun and {unlitGrass} without it");

        game.SendCommand("sun", brightness);
        game.Step(2);
        Assert.Equal(0, game.TakeScreenshot().CountDifferentPixels(lit));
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
        using var game = Start();
        var all = GetCount(game, "triangles");
        var near = GetCount(game, "drawn");
        Assert.InRange(near, 1, all);

        game.MoveMouse(640, 640);
        game.Step(2);
        game.Scroll(-20);
        game.Step(2);
        var far = GetCount(game, "drawn");
        Assert.True(far < near, $"{far} triangles are drawn far away, and {near} near");

        Click(game, LevelsOfDetail);
        game.Step(2);
        Assert.Equal(all, GetCount(game, "drawn"));
    }

    [Fact]
    public void ItOnlyDrawsThePartsThatTheCameraSees()
    {
        using var game = Start();
        Click(game, Pause);
        var all = GetCount(game, "drawn-parts");
        Assert.True(all > 10, $"{all} parts are drawn from where the camera starts");

        game.MoveMouse(640, 640);
        game.Step(2);
        game.Scroll(24);
        game.Step(2);
        var near = GetCount(game, "drawn-parts");
        Assert.InRange(near, 1, all / 2);

        Click(game, Culling);
        game.Step(2);
        Assert.Equal("false", game.SendCommand("culling"));
        Assert.Equal(all, GetCount(game, "drawn-parts"));

        game.Press(KeyboardKey.F1);
        game.Step(2);
        var whole = game.TakeScreenshot();
        game.SendCommand("culling", "true");
        game.Step(2);
        Assert.Equal(near, GetCount(game, "drawn-parts"));
        Assert.Equal(0, game.TakeScreenshot().CountDifferentPixels(whole));
    }

    [Fact]
    public void FramesMakeNoGarbage()
    {
        using var game = Start();
        Click(game, OpenEntities);
        Click(game, OpenViewer);
        var sizes = new List<long>();
        do
        {
            var start = GetAllocated(game);
            game.Step(100);
            sizes.Add(GetAllocated(game) - start);
        }
        while (sizes[^1] >= 100 && sizes.Count < 60);

        Assert.True(sizes[^1] < 100, $"Bytes for each 100 frames: {string.Join(", ", sizes)}");
    }

    [Fact]
    public void MeasuresTheMemoryOnTheGpu()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only measured on macOS");
        using var game = Start();
        game.Step(30);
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
    public void ADroppedModelThatIsDamagedLeavesThePreviousOne()
    {
        var folder = Directory.CreateTempSubdirectory("diorama-");
        try
        {
            using var game = Start();
            var path = Path.Combine(folder.FullName, "Damaged.glb");
            var cooked = File.ReadAllBytes(Path.Combine(Games.RepositoryPath, "src/cs/games/Diorama/Assets/Cooked/Models/Diorama.glb"));
            File.WriteAllBytes(path, cooked[..(cooked.Length / 2)]);

            game.SendCommand("drop", path);
            game.WaitUntil(() => game.SendCommand("loading") != "loading", TimeSpan.FromSeconds(20));

            Assert.Equal("failed", game.SendCommand("loading"));
            Assert.Equal("Models/Diorama.glb", game.SendCommand("model"));
            Assert.Contains(game.Output, line => line.Contains("Loading the model", StringComparison.Ordinal) && line.Contains("is damaged", StringComparison.Ordinal));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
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
            game.WaitUntil(() => game.SendCommand("model") == otherPath, TimeSpan.FromSeconds(20));

            game.SendCommand("drop", Path.Combine(game.SendCommand("assets"), "Models/Diorama.glb"));
            game.WaitUntil(() => game.SendCommand("model") == "Models/Diorama.glb", TimeSpan.FromSeconds(20));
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

        var game = GameDriver.Start(path, new GameDriverOptions { Arguments = ["--no-hot-reload", .. arguments] });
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
