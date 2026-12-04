// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL.Testing.Tests;

/// <summary>
///     SDL's examples: each draws what SDL's version in C does. They don't need a GPU, so they run in CI too.
/// </summary>
public sealed class SdlExamplesTests
{
    private const int ImageWidth = 408;
    private const int ImageHeight = 167;

    // Where the image is when it's in the center of the window
    private const int CenterImageX = (640 - ImageWidth) / 2;
    private const int CenterImageY = (480 - ImageHeight) / 2;

    private static readonly Rgba8U Black = Rgba8U.Black;
    private static readonly Rgba8U White = Rgba8U.White;
    private static readonly Rgba8U Red = Rgba8U.Red;
    private static readonly Rgba8U Green = new(0, 255, 0, 255);
    private static readonly Rgba8U Blue = Rgba8U.Blue;
    private static readonly Rgba8U DarkGray = new(33, 33, 33, 255);

    // Parts of sample.png that have one color: one in the D, and one in the second S
    private static readonly (int X, int Y, Rgba8U Color) OliveSpot = (118, 97, new Rgba8U(82, 124, 0, 255));
    private static readonly (int X, int Y, Rgba8U Color) PurpleSpot = (295, 73, new Rgba8U(92, 0, 114, 255));

    [Fact]
    public void Clear()
    {
        using var game = Start("Clear");
        game.Step(59);
        AssertColor(new Rgba8U(235, 133, 14, 255), game.TakeScreenshot(), 5, 5);
    }

    [Fact]
    public void Primitives()
    {
        using var game = Start("Primitives");
        var screenshot = game.TakeScreenshot();
        AssertColor(DarkGray, screenshot, 320, 20);
        AssertColor(new Rgba8U(0, 255, 0, 255), screenshot, 130, 240);
        AssertColor(Rgba8U.Yellow, screenshot, 32, 24);
        AssertColor(Rgba8U.Yellow, screenshot, 32, 456);

        // Some of the 500 points are at the same position, or under the lines
        Assert.InRange(Count(screenshot, Red), 450, 500);
        Assert.InRange(Count(screenshot, Blue), 120_000, 440 * 280);
    }

    [Fact]
    public void Lines()
    {
        using var game = Start("Lines");
        var screenshot = game.TakeScreenshot();
        AssertColor(new Rgba8U(100, 100, 100, 255), screenshot, 5, 5);
        AssertColor(new Rgba8U(127, 49, 32, 255), screenshot, 240, 400);
        AssertColor(new Rgba8U(127, 49, 32, 255), screenshot, 320, 450);
        AssertColor(Green, screenshot, 180, 230);
        AssertColor(Green, screenshot, 300, 354);

        // The star has other colors in each frame, and nothing else changes
        game.Step();
        var next = game.TakeScreenshot();
        var starDifferences = screenshot.Crop(289, 49, 63, 63).CountDifferentPixels(next.Crop(289, 49, 63, 63));
        Assert.InRange(starDifferences, 2000, 63 * 63);
        Assert.Equal(starDifferences, screenshot.CountDifferentPixels(next));
    }

    [Fact]
    public void Points()
    {
        using var game = Start("Points");
        var screenshot = game.TakeScreenshot();
        Assert.InRange(Count(screenshot, White), 450, 500);

        // After 20 seconds each has left the window, and is back
        game.Step(1200);
        var next = game.TakeScreenshot();
        Assert.InRange(Count(next, White), 450, 500);
        Assert.InRange(screenshot.CountDifferentPixels(next), 800, 1000);
    }

    [Fact]
    public void Rectangles()
    {
        using var game = Start("Rectangles");

        // Half of the largest size
        game.Step(29);
        var screenshot = game.TakeScreenshot();
        AssertColor(Red, screenshot, 100, 150);
        AssertColor(Red, screenshot, 150, 100);
        AssertColor(Black, screenshot, 150, 150);

        // The three around the center
        Assert.Equal(1, Count(screenshot.Crop(294, 240, 3, 1), Green));
        Assert.Equal(1, Count(screenshot.Crop(269, 240, 3, 1), Green));
        Assert.Equal(1, Count(screenshot.Crop(244, 240, 3, 1), Green));
        AssertColor(Black, screenshot, 320, 240);

        AssertColor(Blue, screenshot, 450, 75);
        AssertColor(Black, screenshot, 510, 75);

        // The last stair is 120 pixels high, and the first one has no height
        AssertColor(White, screenshot, 620, 362);
        AssertColor(Black, screenshot, 620, 357);
        AssertColor(Black, screenshot, 20, 478);

        // At one second only the stairs are left
        game.Step(30);
        Assert.Equal(0, Count(game.TakeScreenshot(), Blue));
    }

    [Fact]
    public void Textures()
    {
        using var game = Start("Textures");
        game.Step(29);
        var screenshot = game.TakeScreenshot();
        AssertSpot(PurpleSpot, screenshot, 0, 0);
        AssertSpot(OliveSpot, screenshot, CenterImageX, CenterImageY);
        AssertSpot(OliveSpot, screenshot, 640 - ImageWidth, 480 - ImageHeight);

        // The first one is 100 pixels farther left, and the last one farther right
        game.Step(30);
        screenshot = game.TakeScreenshot();
        AssertSpot(PurpleSpot, screenshot, -100, 0);
        AssertSpot(OliveSpot, screenshot, CenterImageX, CenterImageY);
        AssertSpot(OliveSpot, screenshot, 640 - ImageWidth + 100, 480 - ImageHeight);
    }

    [Fact]
    public void StreamingTextures()
    {
        using var game = Start("StreamingTextures");
        game.Step(29);
        var screenshot = game.TakeScreenshot();
        AssertColor(new Rgba8U(66, 66, 66, 255), screenshot, 5, 5);
        AssertColor(Green, screenshot, 320, 240);
        AssertColor(Black, screenshot, 320, 170);
        AssertColor(Black, screenshot, 320, 310);
        Assert.Equal(150 * 15, Count(screenshot, Green));

        // The strip is at the top now
        game.Step(30);
        screenshot = game.TakeScreenshot();
        AssertColor(Green, screenshot, 320, 170);
        AssertColor(Black, screenshot, 320, 240);
        Assert.Equal(150 * 15, Count(screenshot, Green));
    }

    [Fact]
    public void RotatingTextures()
    {
        using var game = Start("RotatingTextures");

        // A quarter to the right, after half a second
        game.Step(29);
        var screenshot = game.TakeScreenshot();
        AssertRotatedSpot(OliveSpot, screenshot);
        AssertRotatedSpot(PurpleSpot, screenshot);

        static void AssertRotatedSpot((int X, int Y, Rgba8U Color) spot, GameImage screenshot)
        {
            var x = 320 - (spot.Y - (ImageHeight / 2));
            var y = 240 + (spot.X - (ImageWidth / 2));
            AssertColor(spot.Color, screenshot, x, y, 12);
        }
    }

    [Fact]
    public void ScalingTextures()
    {
        using var game = Start("ScalingTextures");

        // Its own size at half a second, nothing at one, and one and a half times as large at one and three quarters
        game.Step(29);
        AssertSpot(OliveSpot, game.TakeScreenshot(), CenterImageX, CenterImageY);
        game.Step(30);
        Assert.Equal(640 * 480, Count(game.TakeScreenshot(), Black));
        game.Step(45);
        var x = 320 + ((OliveSpot.X - (ImageWidth / 2)) * 3 / 2);
        var y = 240 + ((OliveSpot.Y - (ImageHeight / 2)) * 3 / 2);
        AssertColor(OliveSpot.Color, game.TakeScreenshot(), x, y, 12);
    }

    [Fact]
    public void Geometry()
    {
        using var game = Start("Geometry");
        game.Step(29);
        var screenshot = game.TakeScreenshot();

        // Between the corners, which are red, green and blue
        AssertColor(new Rgba8U(128, 64, 64, 255), screenshot, 320, 240, 3);
        AssertColor(new Rgba8U(10, 14, 229, 255), screenshot, 235, 331, 3);
        AssertColor(new Rgba8U(10, 229, 14, 255), screenshot, 404, 331, 6);

        // The left half of the image, above the line between two corners, and then all of it
        AssertColor(new Rgba8U(0, 48, 66, 255), screenshot, 82, 40, 12);
        AssertColor(Black, screenshot, 120, 120);
        AssertColor(new Rgba8U(0, 48, 66, 255), screenshot, 532, 40, 12);
        AssertColor(new Rgba8U(0, 74, 36, 255), screenshot, 526, 118, 12);

        // Too small to see
        game.Step(30);
        AssertColor(Black, game.TakeScreenshot(), 320, 250);
    }

    [Fact]
    public void ColorMods()
    {
        using var game = Start("ColorMods");
        game.Step(59);
        var screenshot = game.TakeScreenshot();
        AssertColor(new Rgba8U(0, 0, 114, 255), screenshot, PurpleSpot.X, PurpleSpot.Y, 12);
        AssertColor(new Rgba8U(75, 65, 0, 255), screenshot, CenterImageX + OliveSpot.X, CenterImageY + OliveSpot.Y + 3, 12);
        AssertColor(new Rgba8U(92, 0, 0, 255), screenshot, 640 - ImageWidth + PurpleSpot.X, 480 - ImageHeight + PurpleSpot.Y, 12);
    }

    [Fact]
    public void Viewport()
    {
        using var game = Start("Viewport");
        var screenshot = game.TakeScreenshot();
        AssertSpot(PurpleSpot, screenshot, 0, 0);
        AssertSpot(PurpleSpot, screenshot, 320, 240);
        AssertSpot(PurpleSpot, screenshot, 100, 150);

        // The top of the last one is cut off
        AssertColor(Black, screenshot, 200, 190);

        // So is everything of the third one, except for a fifth of the window
        AssertColor(Black, screenshot, OliveSpot.X + 15, 384 + 90);
        Assert.True(Count(screenshot.Crop(0, 384, 128, 96), Black) < 128 * 96 * 3 / 4, "The third image isn't there.");
    }

    [Fact]
    public void ClipRectangle()
    {
        using var game = Start("ClipRectangle");
        AssertClipRectangle(game.TakeScreenshot(), 3, 3);

        // 200 pixels in a second, in both directions
        game.Step(59);
        AssertClipRectangle(game.TakeScreenshot(), 200, 200);

        // Below the window after 2.4 seconds, so it goes up again, and still to the right
        game.Step(120);
        AssertClipRectangle(game.TakeScreenshot(), 600, 480 - 120);

        static void AssertClipRectangle(
            GameImage screenshot,
            int x,
            int y)
        {
            var isInside = false;
            var firstX = int.MaxValue;
            var firstY = int.MaxValue;
            for (var i = 0; i < 640 * 480; i++)
            {
                if (screenshot.GetPixel(i % 640, i / 640) != DarkGray)
                {
                    isInside = true;
                    firstX = Math.Min(firstX, i % 640);
                    firstY = Math.Min(firstY, i / 640);
                }
            }

            Assert.True(isInside, "There's nothing in the clip rectangle.");
            Assert.InRange(firstX, x - 2, x + 2);
            Assert.InRange(firstY, y - 4, y + 2);
        }
    }

    [Fact]
    public void ReadPixels()
    {
        using var game = Start("ReadPixels");
        game.Step(59);
        AssertCopy(game.TakeScreenshot(), 640, 480);

        // The copy has another size now. It's at the same place in the picture, which is larger, with bars at its sides
        game.ResizeWindow(1000, 600);
        game.Step(119);
        AssertCopy(game.TakeScreenshot().Crop(100, 0, 800, 600), 800, 600);

        // Upside down, the image is large in the center, and small at the top left
        static void AssertCopy(
            GameImage screenshot,
            int width,
            int height)
        {
            var copy = screenshot.Crop(0, 0, width / 4, height / 4);
            AssertColor(Red, copy, 2, 2);
            AssertColor(Red, copy, (width / 4) - 2, (height / 4) - 2);
            AssertColor(Black, screenshot, (width / 4) + 2, 2);

            // Most of it has one of three colors, but where it's scaled they can be mixed
            var red = Count(copy, Red);
            var white = Count(copy, White);
            var pixels = width * height / 16;
            Assert.InRange(red, pixels / 2, pixels * 9 / 10);
            Assert.InRange(white, pixels / 20, pixels / 3);
        }
    }

    [Fact]
    public void DebugText()
    {
        using var game = Start("DebugText");
        var screenshot = game.TakeScreenshot();
        var blue = new Rgba8U(51, 102, 255, 255);
        AssertText(White, screenshot, 272, 100, 12);
        AssertText(White, screenshot, 224, 150, 24);
        AssertText(blue, screenshot, 184, 200, 34);
        AssertText(White, screenshot, 56, 260, 17, 4);
        AssertText(White, screenshot, 136, 400, 46);

        // Only the number of seconds has changed
        game.Step(60);
        var next = game.TakeScreenshot();
        var differences = screenshot.CountDifferentPixels(next);
        Assert.InRange(differences, 5, 64);
        var numberX = 136 + ("(This program has been running for ".Length * 8);
        Assert.Equal(differences, screenshot.Crop(numberX, 400, 8, 8).CountDifferentPixels(next.Crop(numberX, 400, 8, 8)));
    }

    [Fact]
    public void AffineTextures()
    {
        using var game = Start("AffineTextures");

        // The side at the top left is one whose edge goes away from the viewer
        game.Step(29);
        var screenshot = game.TakeScreenshot();
        AssertColor(new Rgba8U(66, 135, 245, 255), screenshot, 5, 5);
        AssertColor(new Rgba8U(92, 0, 122, 255), screenshot, 233, 115, 12);
        AssertColor(new Rgba8U(0, 48, 66, 255), screenshot, 258, 131, 12);
        AssertColor(new Rgba8U(0, 74, 36, 255), screenshot, 258, 352, 12);
        AssertColor(new Rgba8U(0, 48, 66, 255), screenshot, 474, 216, 12);

        game.Step(12);
        screenshot = game.TakeScreenshot();
        AssertColor(new Rgba8U(76, 68, 24, 255), screenshot, 231, 167, 12);
        AssertColor(new Rgba8U(82, 124, 0, 255), screenshot, 231, 243, 12);
        AssertColor(new Rgba8U(0, 74, 36, 255), screenshot, 261, 293, 12);
        AssertColor(new Rgba8U(92, 0, 122, 255), screenshot, 353, 231, 12);

        // Another side is in front now
        game.Step(48);
        screenshot = game.TakeScreenshot();
        AssertColor(new Rgba8U(82, 124, 0, 255), screenshot, 281, 185, 12);
        AssertColor(new Rgba8U(0, 74, 36, 255), screenshot, 315, 231, 12);
        AssertColor(new Rgba8U(74, 160, 138, 255), screenshot, 341, 133, 12);
        AssertColor(new Rgba8U(62, 0, 32, 255), screenshot, 405, 277, 12);
    }

    [Fact]
    public void KeysGoToTheOtherExamples()
    {
        using var game = Start("Clear");
        Assert.Equal("(renderer 1) Clear", GetTitle(game));
        game.Press(KeyboardKey.Number1);
        Assert.Equal("(renderer 19) AffineTextures", GetTitle(game));
        game.Press(KeyboardKey.Number2);
        Assert.Equal("(renderer 1) Clear", GetTitle(game));

        // A viewport and a clip rectangle are only for the example that sets them
        while (GetTitle(game) != "(renderer 17) ReadPixels")
        {
            game.Press(KeyboardKey.Number2);
        }

        var screenshot = game.TakeScreenshot();
        AssertColor(Red, screenshot, 2, 2);
        Assert.InRange(Count(screenshot, Black), 640 * 480 / 2, 640 * 480);

        game.KeyDown(KeyboardKey.Escape);
        game.Step();
        Assert.Equal(0, game.WaitForExit());
    }

    [Fact]
    public void AWindowOfAnotherShapeHasBars()
    {
        using var game = Start("Primitives");
        game.ResizeWindow(640, 600);
        game.Step();
        var screenshot = game.TakeScreenshot();
        Assert.Equal(600, screenshot.Height);
        Assert.Equal(640 * 60, Count(screenshot.Crop(0, 0, 640, 60), DarkGray));
        Assert.Equal(640 * 60, Count(screenshot.Crop(0, 540, 640, 60), DarkGray));
        AssertColor(Rgba8U.Yellow, screenshot, 32, 60 + 24);
        AssertColor(Rgba8U.Yellow, screenshot, 32, 60 + 456);

        // Twice as large
        game.ResizeWindow(1280, 960);
        game.Step();
        screenshot = game.TakeScreenshot();
        AssertColor(DarkGray, screenshot, 640, 190);
        Assert.InRange(Count(screenshot, Blue), 440 * 280 * 4 * 9 / 10, 440 * 280 * 4);
    }

    // After the first frame, at 1/60 s
    private static GameDriver Start(string name)
    {
        var game = GameDriver.Start(Games.GetPath("SdlExamples"), new GameDriverOptions { Arguments = [name] });
        game.Step();
        return game;
    }

    private static string GetTitle(GameDriver game)
    {
        return Assert.Single(game.GetWindows()).Title;
    }

    private static void AssertText(
        Rgba8U color,
        GameImage screenshot,
        int x,
        int y,
        int length,
        int scale = 1)
    {
        // Letters don't fill all of their square, but the first and the last one have something in them
        var size = 8 * scale;
        Assert.NotEqual(0, Count(screenshot.Crop(x, y, size, size), color));
        Assert.NotEqual(0, Count(screenshot.Crop(x + ((length - 1) * size), y, size, size), color));
        var line = screenshot.Crop(0, y, screenshot.Width, size);
        Assert.Equal(Count(screenshot.Crop(x, y, length * size, size), color), Count(line, color));
        Assert.Equal(line.Width * line.Height, Count(line, color) + Count(line, Black));
    }

    private static void AssertSpot(
        (int X, int Y, Rgba8U Color) spot,
        GameImage screenshot,
        int imageX,
        int imageY)
    {
        AssertColor(spot.Color, screenshot, imageX + spot.X, imageY + spot.Y, 12);
    }

    private static void AssertColor(
        Rgba8U expected,
        GameImage screenshot,
        int x,
        int y,
        int tolerance = 2)
    {
        var color = screenshot.GetPixel(x, y);
        var difference = Math.Max(Math.Abs(color.R - expected.R), Math.Max(Math.Abs(color.G - expected.G), Math.Abs(color.B - expected.B)));
        Assert.True(difference <= tolerance, $"({x}, {y}) is {color}, not {expected}");
    }

    private static int Count(GameImage image, Rgba8U color)
    {
        var count = 0;
        for (var i = 0; i < image.Width * image.Height; i++)
        {
            count += image.GetPixel(i % image.Width, i / image.Width) == color ? 1 : 0;
        }

        return count;
    }
}
