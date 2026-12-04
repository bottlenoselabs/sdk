// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;

namespace bottlenoselabs.SDL.Testing.Tests;

/// <summary>
///     SDL's examples, which draw what their versions in C do, and a few more. They don't need a GPU, so they run in CI too.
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
    public void JoystickPolling()
    {
        using var game = Start("JoystickPolling");
        var empty = game.TakeScreenshot();
        AssertText(White, empty, 212, 236, 27);

        var joystick = game.ConnectJoystick(3, 5, 2);
        game.Step(2);
        joystick.ButtonDown(1);
        joystick.MoveAxis(0, -1);
        joystick.MoveAxis(2, 0.5f);
        joystick.MoveHat(1, JoystickHat.Down | JoystickHat.Left);
        game.Step();
        var screenshot = game.TakeScreenshot();

        // The second of five buttons
        AssertColor(Black, screenshot, 260, 15);
        AssertNotColor(Black, screenshot, 290, 15);
        AssertColor(Black, screenshot, 320, 15);

        // The first axis goes to the left end, the second one is in the center, and the third one goes half to the right
        AssertNotColor(Black, screenshot, 5, 210);
        AssertColor(Black, screenshot, 325, 210);
        AssertColor(Black, screenshot, 100, 240);
        AssertNotColor(Black, screenshot, 475, 270);
        AssertColor(Black, screenshot, 485, 270);
        AssertColor(Black, screenshot, 315, 270);

        // The second cross, in the order up, right, down and left
        var gray = new Rgba8U(90, 90, 90, 255);
        AssertColor(gray, screenshot, 350, 455);
        AssertColor(gray, screenshot, 360, 465);
        AssertNotColor(gray, screenshot, 350, 475);
        AssertNotColor(gray, screenshot, 340, 465);

        // It uses the window's own size, so in a larger one the crosses are still at the bottom, and as large as before
        game.ResizeWindow(800, 600);
        game.Step();
        AssertColor(gray, game.TakeScreenshot(), 430, 575);
        AssertNotColor(gray, game.TakeScreenshot(), 430, 595);
        game.ResizeWindow(640, 480);

        joystick.Disconnect();
        game.Step();
        Assert.Equal(0, empty.CountDifferentPixels(game.TakeScreenshot()));
    }

    [Fact]
    public void JoystickEvents()
    {
        using var game = Start("JoystickEvents");
        var joystick = game.ConnectJoystick(1, 3, 1);
        AssertNewMessage(game);

        joystick.ButtonDown(2);
        AssertNewMessage(game);
        joystick.ButtonUp(2);
        AssertNewMessage(game);
        joystick.MoveHat(0, JoystickHat.Up);
        AssertNewMessage(game);

        // Two at once. The second one waits until there's room for it, so it's still above where the first one is, 20 pixels from the top
        joystick.ButtonDown(0);
        joystick.ButtonDown(1);
        game.Step(10);
        var screenshot = game.TakeScreenshot();
        Assert.NotEqual(0, CountNotBlack(screenshot.Crop(0, 0, 640, 19)));
        Assert.NotEqual(0, CountNotBlack(screenshot.Crop(0, 20, 640, 8)));

        joystick.Disconnect();
        AssertNewMessage(game);

        // All of them are gone after 3.5 seconds
        game.Step(215);
        Assert.Equal(640 * 480, Count(game.TakeScreenshot(), Black));
    }

    [Fact]
    public void GamepadPolling()
    {
        using var game = Start("GamepadPolling");
        var empty = game.TakeScreenshot();
        Assert.InRange(Count(empty, White), 640 * 480 * 99 / 100, (640 * 480) - 1);

        var gamepad = game.ConnectGamepad();
        game.Step(2);
        var released = game.TakeScreenshot();
        Assert.Equal(0, Count(released, Green));

        gamepad.ButtonDown(GamepadButton.South);
        gamepad.ButtonDown(GamepadButton.DPadLeft);
        gamepad.PullRightTrigger(1);
        gamepad.PullLeftTrigger(0.5f);
        gamepad.MoveLeftStick(-1, 0.5f);
        game.Step();
        var screenshot = game.TakeScreenshot();
        AssertColor(Green, screenshot, 516, 285);
        AssertColor(Green, screenshot, 189, 367);
        Assert.Equal((38 * 38) + (32 * 32), Count(screenshot, Green));
        AssertColor(Blue, screenshot, 500, 5);
        AssertColor(Blue, screenshot, 145, 60);
        AssertNotColor(Blue, screenshot, 145, 25);
        AssertColor(Blue, screenshot, 92, 282);

        // The stick's square stays for half a second
        gamepad.ButtonUp(GamepadButton.South);
        gamepad.ButtonUp(GamepadButton.DPadLeft);
        gamepad.PullRightTrigger(0);
        gamepad.PullLeftTrigger(0);
        gamepad.MoveLeftStick(0, 0);
        game.Step(20);
        AssertColor(Blue, game.TakeScreenshot(), 122, 267);
        game.Step(15);
        Assert.Equal(0, released.CountDifferentPixels(game.TakeScreenshot()));

        gamepad.Disconnect();
        game.Step();
        Assert.Equal(0, empty.CountDifferentPixels(game.TakeScreenshot()));
    }

    [Fact]
    public void GamepadEvents()
    {
        // The gamepad was connected before the example was shown
        using var game = Start("GamepadPolling");
        var gamepad = game.ConnectGamepad();
        game.Step(2);
        game.Press(KeyboardKey.Number2);
        Assert.Equal("(input 4) GamepadEvents", GetTitle(game));
        AssertNewMessage(game);

        // Its mapping is wider than the window
        Assert.NotEqual(0, CountNotBlack(game.TakeScreenshot().Crop(0, 0, 16, 480)));

        gamepad.ButtonDown(GamepadButton.East);
        AssertNewMessage(game);
        gamepad.ButtonUp(GamepadButton.East);
        AssertNewMessage(game);
        gamepad.Disconnect();
        AssertNewMessage(game);
        game.Step(215);
        Assert.Equal(640 * 480, Count(game.TakeScreenshot(), Black));
    }

    [Theory]
    [InlineData("SimplePlayback")]
    [InlineData("SimplePlaybackCallback")]
    public void ToneIsPlayed(string name)
    {
        var samples = MemoryMarshal.Cast<byte, float>(Record(name));

        // It goes up through 0 at the start of each wave. Two channels are the same, at 44100 Hz
        var start = samples.IndexOfAnyExcept(0f);
        const int Frames = 44100 / 5;
        var waveCount = 0;
        var peak = 0f;
        for (var i = 1; i < Frames; i++)
        {
            var (previous, sample) = (samples[start + ((i - 1) * 2)], samples[start + (i * 2)]);
            Assert.Equal(sample, samples[start + (i * 2) + 1]);
            waveCount += previous <= 0 && sample > 0 ? 1 : 0;
            peak = Math.Max(peak, sample);
        }

        Assert.InRange(waveCount, (440 / 5) - 1, (440 / 5) + 1);
        Assert.InRange(peak, 0.99f, 1.01f);
    }

    [Fact]
    public void SoundsAreLoadedAndMixed()
    {
        var one = MemoryMarshal.Cast<byte, short>(Record("LoadWav"));
        var both = MemoryMarshal.Cast<byte, short>(Record("MultipleStreams"));
        one = one[one.IndexOfAnyExcept((short)0)..];
        both = both[both.IndexOfAnyExcept((short)0)..];

        // A fifth of a second
        const int Count = 44100 * 2 / 5;
        Assert.InRange(one[..Count].IndexOfAnyExceptInRange((short)-5000, (short)5000), 0, Count);
        Assert.InRange(both[..Count].IndexOfAnyExceptInRange((short)-5000, (short)5000), 0, Count);
        Assert.False(one[..Count].SequenceEqual(both[..Count]));
    }

    [Fact]
    public void PlanarData()
    {
        using var game = Start("PlanarData");
        var screenshot = game.TakeScreenshot();
        AssertColor(Blue, screenshot, 105, 175);
        AssertColor(Blue, screenshot, 535, 265);
        AssertColor(Black, screenshot, 320, 220);
        Assert.NotEqual(0, Count(screenshot.Crop(134, 216, 32, 8), White));
        Assert.NotEqual(0, Count(screenshot.Crop(470, 216, 40, 8), White));

        // One at a time, also if the other is clicked at once
        game.Click(150, 220);
        game.Click(490, 220);
        screenshot = game.TakeScreenshot();
        AssertColor(Green, screenshot, 105, 175);
        AssertColor(Blue, screenshot, 535, 265);

        // The sound is over after half a second
        game.WaitUntil(() => game.TakeScreenshot().GetPixel(105, 175) == Blue, TimeSpan.FromSeconds(20));
        game.Click(490, 220, MouseButton.Right);
        screenshot = game.TakeScreenshot();
        AssertColor(Blue, screenshot, 105, 175);
        AssertColor(Green, screenshot, 535, 265);
    }

    [Theory]
    [InlineData(150, 0)]
    [InlineData(490, 1)]
    public void PlanarDataIsForOneSpeaker(int x, int channel)
    {
        var samples = MemoryMarshal.Cast<byte, short>(Record("PlanarData", game => game.Click(x, 220)));
        var isPlayed = false;
        for (var i = 0; i < samples.Length; i += 2)
        {
            isPlayed |= Math.Abs((int)samples[i + channel]) > 5000;
            Assert.Equal(0, samples[i + 1 - channel]);
        }

        Assert.True(isPlayed);
    }

    [Fact]
    public void ReadAndDraw()
    {
        var gray = new Rgba8U(0x99, 0x99, 0x99, 255);
        using var game = Start("PlanarData");
        var camera = game.ConnectCamera();
        game.Press(KeyboardKey.Number2);
        Assert.Equal("(camera 1) ReadAndDraw", GetTitle(game));

        // Nothing to see without an answer
        camera.AddFrame(320, 200, CreatePixels(320, 200, Red, Green));
        game.Step(2);
        var screenshot = game.TakeScreenshot();
        Assert.Equal((640, 480), (screenshot.Width, screenshot.Height));
        Assert.Equal(640 * 480, Count(screenshot, gray));

        // The window gets the camera's size, and shows the last image until there's another one
        camera.Approve();
        game.Step(3);
        screenshot = game.TakeScreenshot();
        Assert.Contains(game.Output, line => line.Contains("Camera use approved by user!", StringComparison.Ordinal));
        Assert.Equal((320, 200), (screenshot.Width, screenshot.Height));
        Assert.Equal(160 * 200, Count(screenshot.Crop(0, 0, 160, 200), Red));
        Assert.Equal(160 * 200, Count(screenshot.Crop(160, 0, 160, 200), Green));

        camera.AddFrame(320, 200, CreatePixels(320, 200, Blue, White));
        game.Step();
        screenshot = game.TakeScreenshot();
        Assert.Equal(160 * 200, Count(screenshot.Crop(0, 0, 160, 200), Blue));
        Assert.Equal(160 * 200, Count(screenshot.Crop(160, 0, 160, 200), White));

        // The other examples have the window as it was
        game.Press(KeyboardKey.Number1);
        screenshot = game.TakeScreenshot();
        Assert.Equal((640, 480), (screenshot.Width, screenshot.Height));
        AssertColor(Blue, screenshot, 105, 175);

        // The answer is the same the next time
        game.Press(KeyboardKey.Number2);
        Assert.Equal("(camera 1) ReadAndDraw", GetTitle(game));
        camera.AddFrame(320, 200, CreatePixels(320, 200, Green, Green));
        game.Step();
        Assert.Equal(320 * 200, Count(game.TakeScreenshot(), Green));
        Assert.Equal(2, game.Output.Count(line => line.Contains("Camera use approved by user!", StringComparison.Ordinal)));
    }

    [Fact]
    public void WithoutACameraTheOtherExamplesGoOn()
    {
        // If it's the first one, the program ends at once
        var exception = Assert.Throws<InvalidOperationException>(() => Start("ReadAndDraw"));
        Assert.Contains("exit code 1", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Couldn't find any camera devices!", exception.Message, StringComparison.Ordinal);

        using var game = Start("PlanarData");
        game.Press(KeyboardKey.Number2);
        AssertFailed(game);

        // Someone can say no
        game.Press(KeyboardKey.Number1);
        var camera = game.ConnectCamera();
        game.Press(KeyboardKey.Number2);
        Assert.Equal(640 * 480, Count(game.TakeScreenshot(), new Rgba8U(0x99, 0x99, 0x99, 255)));
        camera.Deny();
        game.Step();
        AssertFailed(game);
        Assert.Contains(game.Output, line => line.Contains("Camera use denied by user!", StringComparison.Ordinal));

        game.Press(KeyboardKey.Number2);
        Assert.Equal("(pen 1) DrawingLines", GetTitle(game));
        game.KeyDown(KeyboardKey.Escape);
        game.Step();
        Assert.Equal(0, game.WaitForExit());

        static void AssertFailed(GameDriver game)
        {
            Assert.Equal("(camera 1) ReadAndDraw", GetTitle(game));
            AssertText(White, game.TakeScreenshot(), (640 - (48 * 8)) / 2, 240, 48);
        }
    }

    [Fact]
    public void LoadBitmaps()
    {
        using var game = Start("LoadBitmaps");
        var (gamepad, speaker, icon) = ((20, 200, 96, 60), (525, 180, 96, 96), (288, 375, 64, 64));
        game.WaitUntil(
            () =>
            {
                var screenshot = game.TakeScreenshot();
                return IsThere(screenshot, gamepad) && IsThere(screenshot, speaker) && IsThere(screenshot, icon) &&
                       IsThere(screenshot, (116, 156, 408, 167));
            },
            TimeSpan.FromSeconds(20));
        var screenshot = game.TakeScreenshot();
        AssertSpot(OliveSpot, screenshot, 116, 156);
        AssertSpot(PurpleSpot, screenshot, 116, 156);

        // Nothing is elsewhere
        Assert.Equal(0, CountNotBlack(screenshot.Crop(0, 0, 640, 156)));
        Assert.Equal(0, CountNotBlack(screenshot.Crop(0, 323, 640, 52)));
        Assert.Equal(0, CountNotBlack(screenshot.Crop(0, 439, 640, 41)));

        static bool IsThere(GameImage screenshot, (int X, int Y, int Width, int Height) area)
        {
            return CountNotBlack(screenshot.Crop(area.X, area.Y, area.Width, area.Height)) != 0;
        }
    }

    [Fact]
    public void DrawingLines()
    {
        var gray = new Rgba8U(100, 100, 100, 255);
        using var game = Start("DrawingLines");
        game.MovePen(50, 50);
        game.SetPenAxis(PenAxis.Pressure, 1);
        game.MovePen(100, 100);
        game.MovePen(300, 100);
        game.SetPenAxis(PenAxis.Pressure, 0.5f);
        game.MovePen(300, 300);
        game.SetPenAxis(PenAxis.Pressure, 0);
        game.MovePen(200, 300);
        game.Step();
        var screenshot = game.TakeScreenshot();
        AssertColor(Black, screenshot, 200, 100);
        AssertColor(new Rgba8U(50, 50, 50, 255), screenshot, 300, 200);

        // Nothing while it isn't pressed
        AssertColor(gray, screenshot, 250, 300);
        AssertColor(gray, screenshot, 75, 75);

        // The lines stay, and the tilt is only in the text
        game.SetPenAxis(PenAxis.TiltX, -30);
        game.Step();
        var next = game.TakeScreenshot();
        Assert.NotEqual(0, screenshot.Crop(0, 8, 200, 8).CountDifferentPixels(next.Crop(0, 8, 200, 8)));
        Assert.Equal(0, screenshot.Crop(0, 16, 640, 464).CountDifferentPixels(next.Crop(0, 16, 640, 464)));

        // In a larger window, the lines are where the pen is too
        game.ResizeWindow(1280, 960);
        game.Step();
        game.MovePen(800, 800);
        game.SetPenAxis(PenAxis.Pressure, 1);
        game.MovePen(800, 800);
        game.MovePen(1000, 800);
        game.Step();
        var dark = game.TakeScreenshot().Crop(880, 796, 1, 8);
        Assert.True(Enumerable.Range(0, 8).Any(y => dark.GetPixel(0, y).R < 60), "There's no line at the pen's position.");
    }

    [Fact]
    public void Power()
    {
        // Which message it is depends on the computer
        using var game = Start("Power");
        var message = game.TakeScreenshot().Crop(100, 184, 440, 8);
        Assert.InRange(Count(message, White), 50, 1000);
    }

    [Fact]
    public void CopyAndPaste()
    {
        using var game = Start("CopyAndPaste");
        var pasted = new Rgba8U(0, 219, 107, 255);
        Assert.Equal(0, Count(game.TakeScreenshot(), pasted));

        // Like "Friday, December 4, 2026   16:31:30"
        game.Click(500, 20);
        Assert.Matches(@"^\w+day, \w+ \d+, \d{4}   \d\d:\d\d:\d\d$", game.GetClipboardText());

        // Red, or green while it's pressed. Nothing happens if it's released somewhere else
        game.SetClipboardText("First\r\nSecond");
        AssertColor(Red, game.TakeScreenshot(), 238, 455);
        game.MoveMouse(320, 460);
        game.MouseDown();
        game.Step();
        AssertColor(Green, game.TakeScreenshot(), 238, 455);
        game.MoveMouse(320, 300);
        game.MouseUp();
        game.Step();
        Assert.Equal(0, Count(game.TakeScreenshot(), pasted));

        // Two lines, of 5 and 6 letters
        game.Click(320, 460);
        var screenshot = game.TakeScreenshot();
        var first = Count(screenshot.Crop(15, 43, 5 * 8, 8), pasted);
        var second = Count(screenshot.Crop(15, 53, 6 * 8, 8), pasted);
        Assert.NotEqual(0, first);
        Assert.NotEqual(0, second);
        Assert.Equal(first + second, Count(screenshot, pasted));

        // The buttons are at other places in a larger window
        game.SetClipboardText(new string('x', 1000) + new string('\n', 1000));
        game.ResizeWindow(1280, 960);
        game.Step();
        game.Click(640, 920);
        Assert.True(Count(game.TakeScreenshot().Crop(1200, 80, 40, 30), pasted) > 0, "The long line isn't there.");
    }

    [Fact]
    public void Snake()
    {
        var food = new Rgba8U(80, 80, 255, 255);
        var body = new Rgba8U(0, 128, 0, 255);
        using var game = Start("Snake");
        var screenshot = game.TakeScreenshot();
        Assert.Equal((24 * 24, 18 * 24), (screenshot.Width, screenshot.Height));
        Assert.Equal([new Vector2(12, 9)], FindCells(screenshot, Rgba8U.Yellow));
        Assert.Equal(4, FindCells(screenshot, food).Count);
        Assert.Equal(5 * 24 * 24, CountNotBlack(screenshot));

        // A step takes 7 or 8 frames. It can't turn around
        game.KeyDown(KeyboardKey.Left);
        game.Step(8);
        Assert.Equal([new Vector2(13, 9)], FindCells(game.TakeScreenshot(), Rgba8U.Yellow));
        game.Step(15);
        Assert.Equal([new Vector2(15, 9)], FindCells(game.TakeScreenshot(), Rgba8U.Yellow));

        // To the first food, over the edge of the window if it's on the way
        var target = FindCells(game.TakeScreenshot(), food)[0];
        game.KeyDown(KeyboardKey.Up);
        game.StepUntil(() => FindCells(game.TakeScreenshot(), Rgba8U.Yellow)[0].Y == target.Y, TimeSpan.FromSeconds(4));
        Assert.Equal(3, FindCells(game.TakeScreenshot(), body).Count);
        game.KeyDown(KeyboardKey.Left);
        game.StepUntil(() => FindCells(game.TakeScreenshot(), Rgba8U.Yellow)[0] == target, TimeSpan.FromSeconds(4));
        game.Step(8);
        screenshot = game.TakeScreenshot();
        Assert.Equal(4, FindCells(screenshot, body).Count);
        Assert.Equal(4, FindCells(screenshot, food).Count);

        game.KeyDown(KeyboardKey.R);
        game.Step();
        screenshot = game.TakeScreenshot();
        Assert.Equal([new Vector2(12, 9)], FindCells(screenshot, Rgba8U.Yellow));
        Assert.Empty(FindCells(screenshot, body));

        var joystick = game.ConnectJoystick(2, 2, 1);
        game.Step(2);
        joystick.MoveHat(0, JoystickHat.Down);
        game.Step(8);
        Assert.Equal([new Vector2(12, 10)], FindCells(game.TakeScreenshot(), Rgba8U.Yellow));

        // The other examples have a window of the usual size
        game.Press(KeyboardKey.Number1);
        screenshot = game.TakeScreenshot();
        Assert.Equal((640, 480), (screenshot.Width, screenshot.Height));
        game.Press(KeyboardKey.Number2);
        game.KeyDown(KeyboardKey.Q);
        game.Step();
        Assert.Equal(0, game.WaitForExit());
    }

    [Fact]
    public void Woodeneye008()
    {
        var magenta = new Rgba8U(255, 0, 255, 255);
        using var game = Start("Woodeneye008");
        game.Step(70);
        var screenshot = game.TakeScreenshot();
        AssertCrosshair(screenshot, 320, 240);
        Assert.NotEqual(0, Count(screenshot.Crop(0, 0, 8, 8), White));

        // The second player joins by moving another mouse, and is in front of the first one, whose view is in the upper half
        var mouse = game.ConnectMouse();
        game.MouseId = mouse;
        game.MoveMouseBy(1, 1);
        game.MouseId = game.ConnectMouse();
        game.MoveMouseBy(1, 1);

        // Until the second one has landed
        game.Step(120);
        screenshot = game.TakeScreenshot();
        AssertCrosshair(screenshot, 320, 120);
        AssertCrosshair(screenshot, 320, 360);
        Assert.NotEqual(0, Count(screenshot.Crop(0, 240, 640, 240), Green));
        Assert.Equal(0, Count(screenshot.Crop(0, 240, 640, 240), magenta));

        // Up by as much as everyone looks down at first
        game.MouseId = mouse;
        game.MoveMouseBy(0, -256);
        game.Step();
        screenshot = game.TakeScreenshot();
        Assert.NotEqual(0, Count(screenshot.Crop(300, 100, 40, 40), magenta));
        game.MouseDown();
        game.Step();
        Assert.Equal(0, Count(game.TakeScreenshot().Crop(300, 100, 40, 40), magenta));

        // Walking, only while W is down
        game.Step(120);
        screenshot = game.TakeScreenshot();
        game.Step();
        Assert.Equal(0, screenshot.Crop(0, 20, 640, 460).CountDifferentPixels(game.TakeScreenshot().Crop(0, 20, 640, 460)));
        game.KeyDown(KeyboardKey.W);
        game.Step();
        game.KeyUp(KeyboardKey.W);
        game.Step(5);
        Assert.NotEqual(0, screenshot.Crop(0, 20, 640, 220).CountDifferentPixels(game.TakeScreenshot().Crop(0, 20, 640, 220)));

        // Standing again
        game.Step(90);
        screenshot = game.TakeScreenshot();
        game.Step();
        Assert.Equal(0, screenshot.Crop(0, 20, 640, 460).CountDifferentPixels(game.TakeScreenshot().Crop(0, 20, 640, 460)));

        static void AssertCrosshair(
            GameImage screenshot,
            int x,
            int y)
        {
            AssertColor(White, screenshot, x, y);
            AssertColor(White, screenshot, x - 9, y);
            AssertColor(White, screenshot, x, y + 9);
            AssertNotColor(White, screenshot, x + 9, y + 9);
        }
    }

    [Fact]
    public void InfiniteMonkeys()
    {
        using (var game = Start("InfiniteMonkeys"))
        {
            // Nobody has finished yet
            game.Step(30);
            var screenshot = game.TakeScreenshot();
            AssertText(White, screenshot, 0, 57 * 8, "Monkeys: 100 - 0H:0M:0S".Length);
            Assert.InRange(Count(screenshot.Crop(0, 59 * 8, 640, 8), Green), 8, 639 * 8);
            Assert.NotEqual(0, Count(screenshot.Crop(0, 0, 640, 8), White));
        }

        var path = Path.GetTempFileName();
        try
        {
            // The first line is longer than the window
            File.WriteAllText(path, new string('a', 85) + "\n\nb€");
            using var game = Start("InfiniteMonkeys", "--monkeys", "5000", path);
            game.StepUntil(() => Count(game.TakeScreenshot().Crop(0, 59 * 8, 640, 8), Green) == 640 * 8, TimeSpan.FromSeconds(10));
            var screenshot = game.TakeScreenshot();
            AssertText(White, screenshot, 0, 0, 80);
            AssertText(White, screenshot, 0, 8, 5);
            Assert.Equal(0, CountNotBlack(screenshot.Crop(0, 16, 640, 8)));
            AssertText(White, screenshot, 0, 24, 2);
            AssertText(White, screenshot, 0, 57 * 8, "Monkeys: 5000 - 0H:0M:0S".Length);

            // It's done, so the time stands still
            game.Step(120);
            Assert.Equal(0, screenshot.CountDifferentPixels(game.TakeScreenshot()));

            // It only knows what it was told to the first time
            game.Press(KeyboardKey.Number2);
            game.Press(KeyboardKey.Number1);
        }
        finally
        {
            File.Delete(path);
        }

        var exception = Assert.Throws<InvalidOperationException>(() => Start("InfiniteMonkeys", "--monkeys"));
        Assert.Contains("Usage: InfiniteMonkeys", exception.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => Start("InfiniteMonkeys", path));
    }

    [Fact]
    public void BytePusher()
    {
        var path = WriteBytePusherProgram();
        try
        {
            using var game = Start("BytePusher");
            var screenshot = game.TakeScreenshot();
            var zoom = screenshot.Width / 256;
            Assert.Equal((256 * zoom, 256 * zoom), (screenshot.Width, screenshot.Height));
            Assert.NotEqual(0, Count(GetArea(4, 4, 8), White));
            Assert.NotEqual(0, Count(GetArea(4, 244, 8), White));

            game.DropFile(path + "missing");
            Assert.NotEqual(0, Count(GetArea(4, 4, 8), White));

            // The number of a pixel's color is its X coordinate. The text is there for 3 seconds
            game.DropFile(path);
            Assert.NotEqual(0, Count(GetArea(4, 244, 8), White));
            AssertColors();
            AssertKeys(0);
            game.Step(179);
            Assert.NotEqual(0, Count(GetArea(4, 244, 8), White));
            game.Step(2);
            Assert.Equal(0, Count(GetArea(4, 244, 8), White));

            // A is key A, and 2 is key 2
            game.KeyDown(KeyboardKey.A);
            game.KeyDown(KeyboardKey.Number2);
            game.Step();
            AssertKeys((1 << 0xA) | (1 << 2));
            game.KeyUp(KeyboardKey.A);
            game.Step();
            AssertKeys(1 << 2);

            // V is the last of 4 rows with 4 buttons each: key F
            game.KeyDown(KeyboardKey.Return);
            game.KeyDown(KeyboardKey.V);
            game.Step();
            Assert.NotEqual(0, Count(GetArea(4, 244, 8), White));
            AssertKeys(1 << 0xF);

            // Each pixel gets the same whole number of them
            game.ResizeWindow(600, 700);
            game.Step();
            screenshot = game.TakeScreenshot();
            AssertColor(Black, screenshot, 43, 350);
            AssertColor(Black, screenshot, 44 + 511, 94);
            AssertColor(GetColor(1), screenshot, 44 + 2, 94);
            AssertColor(GetColor(1), screenshot, 44 + 3, 94 + 100);

            GameImage GetArea(
                int x,
                int y,
                int size)
            {
                return game.TakeScreenshot().Crop(x * zoom, y * zoom, size * zoom, size * zoom);
            }

            void AssertColors()
            {
                var screenshot = game.TakeScreenshot();
                for (var x = 0; x < 256; x++)
                {
                    AssertColor(GetColor(x), screenshot, x * zoom, 100 * zoom, 0);
                }
            }

            void AssertKeys(int keys)
            {
                var screenshot = game.TakeScreenshot();
                AssertColor(GetColor(keys >> 8), screenshot, 0, 10 * zoom, 0);
                AssertColor(GetColor(keys & 0xFF), screenshot, zoom, 10 * zoom, 0);
            }
        }
        finally
        {
            File.Delete(path);
        }

        static Rgba8U GetColor(int number)
        {
            return number >= 216
                ? Black
                : new Rgba8U((byte)(number / 36 * 51), (byte)(number / 6 % 6 * 51), (byte)(number % 6 * 51), 255);
        }
    }

    [Fact]
    public void BytePusherPlaysSound()
    {
        var path = WriteBytePusherProgram();
        try
        {
            // A tenth of the loudest. There are 60 waves in a second, with two samples of 2 bytes at 44100 Hz
            var samples = MemoryMarshal.Cast<byte, short>(Record("BytePusher", game => game.DropFile(path)));
            samples = samples[samples.IndexOfAnyExceptInRange((short)-1000, (short)1000)..];
            const int WaveLength = 44100 / 60;
            Assert.InRange(samples[WaveLength / 4 * 2], 2500, 2620);
            Assert.InRange(samples[WaveLength * 3 / 4 * 2], -2620, -2500);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ColorKeying()
    {
        using var game = Start("ColorKeying");
        var screenshot = game.TakeScreenshot();
        var sky = new Rgba8U(135, 206, 235, 255);
        AssertColor(sky, screenshot, 60, 165);
        AssertColor(Rgba8U.Magenta, screenshot, 68, 165);
        AssertColor(sky, screenshot, 388, 165);

        // Only the background is different
        var original = screenshot.Crop(64, 160, 192, 240);
        var backgroundCount = Count(original, Rgba8U.Magenta);
        Assert.InRange(backgroundCount, 10_000, 30_000);
        Assert.Equal(backgroundCount, original.CountDifferentPixels(screenshot.Crop(384, 160, 192, 240)));
    }

    [Fact]
    public void SpriteSheets()
    {
        using var game = Start("SpriteSheets");
        for (var frame = 0; frame < 5; frame++)
        {
            // 8 pictures in a second, and then the first one again. Each is in the sheet, 96 pixels after the last one
            var screenshot = game.TakeScreenshot();
            var sheetX = 128 + (frame % 4 * 96);
            AssertColor(Rgba8U.Yellow, screenshot, sheetX, 100);
            Assert.Equal(Rgba8U.Yellow, screenshot.GetPixel(sheetX + 95, 100));
            for (var i = 0; i < 16 * 20; i++)
            {
                var (x, y) = (i % 16, i / 16);
                var expected = screenshot.GetPixel(sheetX + (x * 6) + 3, 40 + (y * 6) + 3);
                Assert.Equal(expected, screenshot.GetPixel(224 + (x * 12) + 6, 210 + (y * 12) + 6));
            }

            game.StepUntil(() => game.TakeScreenshot().GetPixel(sheetX, 100) != Rgba8U.Yellow, TimeSpan.FromSeconds(0.2));
        }
    }

    [Fact]
    public void Flipping()
    {
        using var game = Start("Flipping");
        game.Step(59);
        var screenshot = game.TakeScreenshot();

        // The antenna is at the right of the robot's center
        var antenna = new Rgba8U(232, 76, 61, 255);
        Assert.Equal(6 * 6, Count(screenshot.Crop(80, 100, 48, 120), antenna));
        Assert.Equal(0, Count(screenshot.Crop(32, 100, 48, 120), antenna));
        for (var i = 0; i < 96 * 120; i++)
        {
            // The robots are 160 pixels apart
            var (x, y) = (i % 96, i / 96);
            var expected = screenshot.GetPixel(32 + x, 100 + y);
            Assert.Equal(expected, screenshot.GetPixel(192 + 95 - x, 100 + y));
            Assert.Equal(expected, screenshot.GetPixel(352 + x, 100 + 119 - y));
            Assert.Equal(expected, screenshot.GetPixel(512 + 95 - x, 100 + 119 - y));
        }

        // After a second, the others are turned by a quarter, so the antenna is on the right
        Assert.NotEqual(0, Count(screenshot.Crop(80, 300, 64, 100), antenna));
        Assert.Equal(0, Count(screenshot.Crop(16, 300, 64, 100), antenna));
    }

    [Fact]
    public void Blending()
    {
        // The center of the second light, which is on a blue stripe, for the 5 ways to mix them
        var light = new Rgba8U(255, 160, 60, 255);
        var stripe = new Rgba8U(70, 130, 180, 255);
        const int Y = 219;
        using var game = Start("Blending");
        var screenshot = game.TakeScreenshot();
        AssertColor(light, screenshot, 63, Y);
        AssertColor(light, screenshot, 64 + 128, Y, 12);
        AssertColor(White, screenshot, 64 + 256, Y, 20);
        AssertColor(new Rgba8U(70, 130 * 160 / 255, 180 * 60 / 255, 255), screenshot, 64 + 384, Y, 5);

        // Transparent lights change nothing, unless alpha isn't used
        game.Step(59);
        screenshot = game.TakeScreenshot();
        AssertColor(light, screenshot, 63, Y);
        AssertColor(stripe, screenshot, 64 + 128, Y);
        AssertColor(stripe, screenshot, 64 + 256, Y);
        AssertColor(new Rgba8U(70, 130 * 160 / 255, 180 * 60 / 255, 255), screenshot, 64 + 384, Y, 5);
    }

    [Fact]
    public void MouseInput()
    {
        using var game = Start("MouseInput");
        Assert.Equal(100 * 100, Count(game.TakeScreenshot(), Rgba8U.SlateGray));
        game.MoveMouse(330, 240);
        game.Step();
        Assert.Equal(100 * 100, Count(game.TakeScreenshot(), Rgba8U.Yellow));

        // It's held where the mouse took it
        game.MouseDown();
        game.MoveMouseBy(50, 60);
        game.Step();
        var screenshot = game.TakeScreenshot();
        Assert.Equal(100 * 100, Count(screenshot.Crop(320, 250, 100, 100), Rgba8U.Orange));
        game.MouseUp();
        game.MoveMouseBy(5, 0);
        game.Scroll(2);
        Assert.Equal(120 * 120, Count(game.TakeScreenshot().Crop(310, 240, 120, 120), Rgba8U.Yellow));
        game.Scroll(-100);
        Assert.Equal(20 * 20, Count(game.TakeScreenshot(), Rgba8U.SlateGray) + Count(game.TakeScreenshot(), Rgba8U.Yellow));

        game.Click(370, 300, clickCount: 2);
        Assert.Equal(100 * 100, Count(game.TakeScreenshot().Crop(270, 190, 100, 100), Rgba8U.SlateGray));

        // In a larger window too
        game.ResizeWindow(1280, 960);
        game.Click(640 + 90, 480);
        Assert.Equal(200 * 200, Count(game.TakeScreenshot(), Rgba8U.Yellow));
    }

    [Fact]
    public void KeyInput()
    {
        var antenna = new Rgba8U(232, 76, 61, 255);
        using var game = Start("KeyInput");
        var start = FindAntenna();
        game.KeyDown(KeyboardKey.Right);
        game.Step(60);
        var right = FindAntenna();
        Assert.InRange(right.X - start.X, 190, 210);

        // Walking to the left, the antenna is on the other side
        game.KeyUp(KeyboardKey.Right);
        game.KeyDown(KeyboardKey.A);
        game.Step();
        Assert.InRange(FindAntenna().X, right.X - 30, right.X - 5);
        game.Step(59);
        game.KeyUp(KeyboardKey.A);
        game.Step(10);
        var left = FindAntenna();
        Assert.InRange(left.X, start.X - 30, start.X);
        game.Step(10);
        Assert.Equal(left, FindAntenna());

        // It only jumps once while the space bar is held
        game.KeyDown(KeyboardKey.Space);
        game.Step(20);
        Assert.InRange(left.Y - FindAntenna().Y, 80, 120);
        for (var i = 0; i < 60; i++)
        {
            game.KeyDown(KeyboardKey.Space, isRepeat: true);
            game.Step();
        }

        Assert.Equal(left, FindAntenna());

        Vector2 FindAntenna()
        {
            var screenshot = game.TakeScreenshot();
            for (var i = 0; i < 640 * 400; i++)
            {
                if (screenshot.GetPixel(i % 640, i / 640) == antenna)
                {
                    return new Vector2(i % 640, (float)(i / 640));
                }
            }

            Assert.Fail("The robot isn't there.");
            return default;
        }
    }

    [Fact]
    public void KeysGoToTheOtherExamples()
    {
        using var game = Start("Clear");
        Assert.Equal("(renderer 1) Clear", GetTitle(game));
        game.Press(KeyboardKey.Number1);
        Assert.Equal("(more 6) KeyInput", GetTitle(game));
        while (GetTitle(game) != "(demo 4) BytePusher")
        {
            game.Press(KeyboardKey.Number1);
        }

        // That one has other uses for 1 and 2
        game.Press(KeyboardKey.Number2);
        Assert.Equal("(demo 4) BytePusher", GetTitle(game));
        game.Press(KeyboardKey.PageUp);
        Assert.Equal("(demo 3) InfiniteMonkeys", GetTitle(game));
        game.Press(KeyboardKey.PageDown);
        while (GetTitle(game) != "(more 6) KeyInput")
        {
            game.Press(KeyboardKey.PageDown);
        }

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
    private static GameDriver Start(params ImmutableArray<string> arguments)
    {
        var game = GameDriver.Start(Games.GetPath("SdlExamples"), new GameDriverOptions { Arguments = arguments });
        try
        {
            game.Step();
            return game;
        }
        catch
        {
            game.Dispose();
            throw;
        }
    }

    // What an example plays, with SDL's driver that writes it to a file. It takes as long as it does to hear it
    private static byte[] Record(string name, Action<GameDriver>? start = null)
    {
        var path = Path.GetTempFileName();
        try
        {
            var options = new GameDriverOptions
            {
                Arguments = [name],
                Environment = { ["SDL_AUDIO_DRIVER"] = "disk", ["SDL_AUDIO_DISK_OUTPUT_FILE"] = path }
            };
            using (var game = GameDriver.Start(Games.GetPath("SdlExamples"), options))
            {
                game.Step();
                start?.Invoke(game);
                var time = Stopwatch.StartNew();
                while (time.Elapsed < TimeSpan.FromSeconds(1))
                {
                    game.Step();
                    Thread.Sleep(5);
                }

                game.KeyDown(KeyboardKey.Escape);
                game.Step();
                Assert.Equal(0, game.WaitForExit());
            }

            return File.ReadAllBytes(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The cells of the snake's game with a color, from left to right
    private static List<Vector2> FindCells(GameImage screenshot, Rgba8U color)
    {
        var cells = new List<Vector2>();
        for (var x = 0; x < 24; x++)
        {
            for (var y = 0; y < 18; y++)
            {
                if (screenshot.GetPixel((x * 24) + 12, (y * 24) + 12) == color)
                {
                    cells.Add(new Vector2(x, y));
                }
            }
        }

        return cells;
    }

    // Shows all colors, and the two bytes of the keys at the left of row 10. It plays a wave that's as long as a frame
    private static string WriteBytePusherProgram()
    {
        const int Start = 0x100;
        const int Screen = 0x20000;
        const int Sound = 0x400;
        var memory = new byte[Screen + (256 * 256)];
        WriteAddress(2, Start);
        memory[5] = Screen >> 16;
        memory[6] = Sound >> 8 >> 8;
        memory[7] = Sound >> 8;

        // From where, to where, and what's next. The last one does nothing, over and over
        ReadOnlySpan<(int Source, int Destination)> copies = [(0, Screen + (10 * 256)), (1, Screen + (10 * 256) + 1), (0x80, 0x80)];
        for (var i = 0; i < copies.Length; i++)
        {
            var address = Start + (i * 9);
            WriteAddress(address, copies[i].Source);
            WriteAddress(address + 3, copies[i].Destination);
            WriteAddress(address + 6, i == copies.Length - 1 ? address : address + 9);
        }

        for (var i = 0; i < 256; i++)
        {
            memory[Sound + i] = (byte)(sbyte)(i < 128 ? 100 : -100);
            for (var y = 0; y < 256; y++)
            {
                memory[Screen + (y * 256) + i] = (byte)i;
            }
        }

        var path = Path.GetTempFileName();
        File.WriteAllBytes(path, memory);
        return path;

        void WriteAddress(int address, int value)
        {
            memory[address] = (byte)(value >> 16);
            memory[address + 1] = (byte)(value >> 8);
            memory[address + 2] = (byte)value;
        }
    }

    // The left half has one color, and the right half the other
    private static byte[] CreatePixels(
        int width,
        int height,
        Rgba8U left,
        Rgba8U right)
    {
        var pixels = new Rgba8U[width * height];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = i % width < width / 2 ? left : right;
        }

        return MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray();
    }

    // A new message is at the top, and moves down by 137 pixels in a second
    private static void AssertNewMessage(GameDriver game)
    {
        game.Step(2);
        var screenshot = game.TakeScreenshot();
        Assert.NotEqual(0, CountNotBlack(screenshot.Crop(0, 0, 640, 12)));
        game.Step(10);
        Assert.Equal(0, CountNotBlack(game.TakeScreenshot().Crop(0, 0, 640, 5)));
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

    private static void AssertNotColor(
        Rgba8U color,
        GameImage screenshot,
        int x,
        int y)
    {
        Assert.NotEqual(color, screenshot.GetPixel(x, y));
    }

    private static int CountNotBlack(GameImage image)
    {
        return (image.Width * image.Height) - Count(image, Black);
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
