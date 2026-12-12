// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class MetropolisTests
{
    private const int EntitiesPerBlock = 48;
    private const int EntitiesBesidesBlocks = 3;
    private const int MeasurementCount = 12;
    private const int FramesPerMeasurement = 120;
    private const int WarmUpCount = 5;
    private const int SecondsOfMidnight = 40;

    [Fact]
    public void TheCityIsDrawnUnderTheSky()
    {
        using var game = Start();
        game.Step(10);

        var screenshot = game.TakeScreenshot();

        var sky = screenshot.GetPixel(20, 20);
        Assert.True(sky.B > sky.R + 40, $"The sky is {sky}.");
        var skyCount = Count(screenshot, pixel => pixel == sky);
        var pixelCount = screenshot.Width * screenshot.Height;
        Assert.InRange(skyCount, pixelCount / 10, pixelCount / 2);
        Assert.True(CountColors(screenshot) > 200, $"{CountColors(screenshot)} colors");
    }

    [Fact]
    public void TheSameCityIsBuiltAndGoesTheSameWayEachTime()
    {
        using var first = Start();
        using var second = Start();
        first.Step(240);
        second.Step(240);

        Assert.Equal(first.SendCommand("active"), second.SendCommand("active"));
        Assert.Equal(0, first.TakeScreenshot().CountDifferentPixels(second.TakeScreenshot()));
    }

    [Fact]
    public void BlocksBuildsTheCityAgain()
    {
        using var game = Start(blocksPerSide: 4);
        Assert.Equal((4 * 4 * EntitiesPerBlock) + EntitiesBesidesBlocks, GetNumber(game, "entities"));

        _ = game.SendCommand("blocks", "8");
        game.Step(2);

        Assert.Equal("8", game.SendCommand("blocks"));
        Assert.Equal((8 * 8 * EntitiesPerBlock) + EntitiesBesidesBlocks, GetNumber(game, "entities"));
    }

    [Fact]
    public void MostOfTheCityMovesAtNoonAndStandsStillAtMidnight()
    {
        using var noon = Start(hour: 12);
        using var midnight = Start(hour: 0);
        Assert.InRange(GetNumber(noon, "active"), 0.85, 1);
        Assert.InRange(GetNumber(midnight, "active"), 0.05, 0.3);

        foreach (var game in (GameDriver[])[noon, midnight])
        {
            game.Step(30);
            _ = game.SendCommand("placed");
            game.Step();
        }

        var placedAtNoon = GetNumber(noon, "placed");
        var placedAtMidnight = GetNumber(midnight, "placed");
        Assert.True(placedAtMidnight < placedAtNoon / 2, $"{placedAtNoon} boxes were placed again at noon, and {placedAtMidnight} at midnight.");
        Assert.True(placedAtMidnight > 0, "Nothing moved at midnight.");
    }

    [Fact]
    public void TheCityFallsAsleepWhenNoonTurnsToMidnight()
    {
        using var game = Start(blocksPerSide: 8);
        var activeAtNoon = GetNumber(game, "active");

        _ = game.SendCommand("hour", "0");
        for (var second = 0; second < SecondsOfMidnight; second++)
        {
            game.Step(TimeSpan.FromSeconds(1));
        }

        var activeAfter = GetNumber(game, "active");
        Assert.True(activeAfter < activeAtNoon - 0.4, $"{activeAtNoon} of the city moved at noon, and {activeAfter} after {SecondsOfMidnight} seconds of midnight.");
    }

    [Fact]
    public void ThePlanetTurnsTheWholeCityAndPlacesAllOfIt()
    {
        using var planet = Start();
        using var flat = Start();
        var entityCount = GetNumber(flat, "entities");

        _ = planet.SendCommand("planet", "true");
        foreach (var game in (GameDriver[])[planet, flat])
        {
            game.Step(120);
            _ = game.SendCommand("placed");
            game.Step();
        }

        var boxCount = entityCount - EntitiesBesidesBlocks + 1;
        Assert.Equal(entityCount + 1, GetNumber(planet, "entities"));
        Assert.Equal(boxCount, GetNumber(planet, "placed"));
        Assert.InRange(GetNumber(flat, "placed"), 1, boxCount - 1);
        var turned = planet.TakeScreenshot();
        var straight = flat.TakeScreenshot();
        Assert.True(turned.CountDifferentPixels(straight) > 100_000, $"{turned.CountDifferentPixels(straight)} pixels differ.");

        _ = planet.SendCommand("planet", "false");
        planet.Step();
        flat.Step();

        Assert.Equal(entityCount, GetNumber(planet, "entities"));
        var back = planet.TakeScreenshot();
        Assert.True(back.CountDifferentPixels(flat.TakeScreenshot()) < 2_000, $"{back.CountDifferentPixels(flat.TakeScreenshot())} pixels differ.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FramesMakeNoGarbage(bool isEditorShown)
    {
        using var game = Start();
        if (isEditorShown)
        {
            game.KeyDown(KeyboardKey.F1);
            game.KeyUp(KeyboardKey.F1);
        }

        for (var i = 0; i < WarmUpCount; i++)
        {
            game.Step(FramesPerMeasurement);
        }

        _ = game.SendCommand("garbage");

        var sizes = new List<string>(MeasurementCount);
        do
        {
            game.Step(FramesPerMeasurement);
            sizes.Add(game.SendCommand("garbage"));
        }
        while (sizes[^1] != "0" && sizes.Count < MeasurementCount);

        Assert.True(sizes[^1] == "0", $"Bytes for each {FramesPerMeasurement} frames: {string.Join(", ", sizes)}");
    }

    [Fact]
    public void EscapeQuits()
    {
        using var game = Start(blocksPerSide: 4);
        game.KeyDown(KeyboardKey.Escape);
        game.Step();
        Assert.Equal(0, game.WaitForExit());
    }

    private static GameDriver Start(int blocksPerSide = 16, int hour = 12)
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("Metropolis");
        Games.CookMetropolis();
        var options = new GameDriverOptions
        {
            Arguments =
            [
                "--command", "day-length 0",
                "--command", string.Create(CultureInfo.InvariantCulture, $"hour {hour}"),
                "--command", string.Create(CultureInfo.InvariantCulture, $"blocks {blocksPerSide}")
            ]
        };
        var game = GameDriver.Start(path, options);
        game.Step(2);
        return game;
    }

    private static double GetNumber(GameDriver game, string command)
    {
        return double.Parse(game.SendCommand(command), CultureInfo.InvariantCulture);
    }

    private static int Count(GameImage image, Func<Rgba8U, bool> isCounted)
    {
        var count = 0;
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                if (isCounted(image.GetPixel(x, y)))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static int CountColors(GameImage image)
    {
        var colors = new HashSet<Rgba8U>();
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                _ = colors.Add(image.GetPixel(x, y));
            }
        }

        return colors.Count;
    }
}
