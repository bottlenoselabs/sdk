// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     The examples of SDL's GPU API: each draws what it should, also after its keys are pressed.
/// </summary>
public sealed class GpuExamplesTests
{
    private static readonly Rgba8U Black = Rgba8U.Black;

    // Positions in a window of 640 by 480
    private static readonly (int X, int Y) Center = (320, 240);

    [Fact]
    public void ClearScreen()
    {
        using var game = Start("ClearScreen");
        AssertColor(new Rgba8U(77, 102, 128, 255), game.TakeScreenshot(), Center);
    }

    [Fact]
    public void ClearScreenMultiWindow()
    {
        using var game = Start("ClearScreenMultiWindow");
        var windows = game.GetWindows();
        Assert.Equal(2, windows.Length);
        AssertColor(new Rgba8U(77, 102, 128, 255), TakeScreenshot(game, windows.Single(window => window.Title != "Second window")), Center);
        AssertColor(new Rgba8U(255, 128, 153, 255), TakeScreenshot(game, windows.Single(window => window.Title == "Second window")), Center);
    }

    [Fact]
    public void BasicTriangle()
    {
        using var game = Start("BasicTriangle");
        var screenshot = game.TakeScreenshot();
        AssertTriangle(screenshot, 0, 0, 640, 480);

        game.Press(KeyboardKey.Down);
        screenshot = game.TakeScreenshot();
        AssertTriangle(screenshot, 160, 120, 320, 240);
        AssertColor(Black, screenshot, (320, 60));

        game.Press(KeyboardKey.Right);
        screenshot = game.TakeScreenshot();
        AssertColor(Black, screenshot, (300, 300));
        AssertNotBlack(screenshot, (340, 300));

        // Only the lines, which are at the edges
        game.Press(KeyboardKey.Down);
        game.Press(KeyboardKey.Right);
        game.Press(KeyboardKey.Left);
        screenshot = game.TakeScreenshot();
        AssertColor(Black, screenshot, Center);
        Assert.InRange(CountNotBlack(screenshot), 500, 5000);
    }

    [Fact]
    public void BasicVertexBuffer()
    {
        using var game = Start("BasicVertexBuffer");
        AssertTriangle(game.TakeScreenshot(), 0, 0, 640, 480);
    }

    [Fact]
    public void CullMode()
    {
        // In each mode, whether the counter-clockwise and the clockwise triangle are there
        (bool IsLeftDrawn, bool IsRightDrawn)[] modes = [(true, true), (false, true), (true, false), (true, true), (true, false), (false, true)];
        using var game = Start("CullMode");
        foreach (var (isLeftDrawn, isRightDrawn) in modes)
        {
            var screenshot = game.TakeScreenshot();
            Assert.Equal(isLeftDrawn, !IsBlack(screenshot, (160, 240)));
            Assert.Equal(isRightDrawn, !IsBlack(screenshot, (480, 240)));
            game.Press(KeyboardKey.Right);
        }

        // Back from the first to the last
        game.Press(KeyboardKey.Left);
        Assert.True(IsBlack(game.TakeScreenshot(), (160, 240)));
    }

    [Fact]
    public void BasicStencil()
    {
        using var game = Start("BasicStencil");
        var screenshot = game.TakeScreenshot();

        // The large triangle's colors, but not where the small one is
        AssertColor(Black, screenshot, Center);
        AssertColor(new Rgba8U(16, 16, 223, 255), screenshot, (320, 60));
        AssertColor(new Rgba8U(112, 112, 32, 255), screenshot, (320, 420));
        AssertColor(Black, screenshot, (40, 60));
    }

    [Fact]
    public void InstancedIndexed()
    {
        using var game = Start("InstancedIndexed");
        var screenshot = game.TakeScreenshot();
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                AssertTriangle(screenshot, column * 160, row * 120, 160, 120);
            }
        }

        // The third triangle, which is white
        game.Press(KeyboardKey.Left);
        game.Press(KeyboardKey.Right);
        AssertColor(Rgba8U.White, game.TakeScreenshot(), (80, 60));

        // Without indices there's only the vertex offset: the second one
        game.Press(KeyboardKey.Up);
        AssertColor(new Rgba8U(64, 201, 128, 255), game.TakeScreenshot(), (80, 60));
    }

    [Fact]
    public void TexturedQuad()
    {
        using var game = Start("TexturedQuad");
        AssertSamplers(game);
    }

    [Fact]
    public void TexturedAnimatedQuad()
    {
        using var game = Start("TexturedAnimatedQuad");
        var before = game.TakeScreenshot();
        foreach (var (x, y) in ((int, int)[])[(160, 120), (480, 120), (160, 360), (480, 360)])
        {
            AssertNotBlack(before, (x, y));
        }

        game.Step(30);
        Assert.NotEqual(0, before.CountDifferentPixels(game.TakeScreenshot(), 10));
    }

    [Fact]
    public void Clear3DSlice()
    {
        using var game = Start("Clear3DSlice");
        var screenshot = game.TakeScreenshot();
        AssertColor(Rgba8U.Red, screenshot, (10, 10));
        AssertColor(Rgba8U.Lime, screenshot, (630, 10));
        AssertColor(Rgba8U.Blue, screenshot, (10, 470));
        AssertColor(Rgba8U.Magenta, screenshot, (630, 470));
    }

    [Fact]
    public void BasicCompute()
    {
        using var game = Start("BasicCompute");
        var screenshot = game.TakeScreenshot();
        AssertColor(Rgba8U.Yellow, screenshot, (0, 0));
        AssertColor(Rgba8U.Yellow, screenshot, (639, 479));
    }

    [Fact]
    public void ComputeUniforms()
    {
        using var game = Start("ComputeUniforms");
        game.Step(59);

        // After a second, as Start steps once
        var time = (float)(game.FrameTime * 60).TotalSeconds;
        var screenshot = game.TakeScreenshot();
        foreach (var (x, y) in ((int, int)[])[(0, 0), (639, 0), (0, 479), Center])
        {
            var angles = new Vector3(time) + new Vector3(x / 640f, y / 480f, x / 640f) + new Vector3(0, 2, 4);
            var color = ((Vector3.Cos(angles) * 0.5f) + new Vector3(0.5f)) * 255;
            AssertColor(new Rgba8U((byte)color.X, (byte)color.Y, (byte)color.Z, 255), screenshot, (x, y));
        }
    }

    [Fact]
    public void ComputeSampler()
    {
        using var game = Start("ComputeSampler");
        AssertSamplers(game);
    }

    [Fact]
    public void ToneMapping()
    {
        // At two positions in the photo, with each way of tone mapping. They're calculated from the C version's shaders
        (string Name, Rgba8U Wall, Rgba8U Window)[] toneMaps =
        [
            ("Reinhard", new Rgba8U(163, 142, 88, 255), new Rgba8U(182, 153, 97, 255)),
            ("ExtendedReinhardLuminance", new Rgba8U(173, 141, 79, 255), new Rgba8U(200, 150, 85, 255)),
            ("Hable", new Rgba8U(158, 135, 80, 255), new Rgba8U(180, 147, 89, 255)),
            ("ACES", new Rgba8U(175, 145, 76, 255), new Rgba8U(202, 162, 93, 255))
        ];
        using var game = Start("ToneMapping");
        foreach (var composition in (string[])["SDR", "SDRLinear", "HDRExtendedLinear", "HDR10ST2084"])
        {
            foreach (var (name, wall, window) in toneMaps)
            {
                // A screenshot of a window with HDR is converted to the usual colors. If the screen has no HDR, the window stays as it was
                var title = game.GetWindows()[0].Title;
                Assert.StartsWith($"(13) ToneMapping: {composition}", title, StringComparison.Ordinal);
                Assert.Contains($" {name} (", title, StringComparison.Ordinal);
                var screenshot = game.TakeScreenshot();
                Assert.Equal((512, 768), (screenshot.Width, screenshot.Height));
                AssertColor(wall, screenshot, (100, 220), 3);
                AssertColor(window, screenshot, (180, 520), 3);
                game.Press(KeyboardKey.Down);
            }

            game.Press(KeyboardKey.Right);
        }

        // Up and Left go back, from the first to the last
        game.Press(KeyboardKey.Up);
        game.Press(KeyboardKey.Left);
        Assert.Contains(" ACES (", game.GetWindows()[0].Title, StringComparison.Ordinal);
        Assert.Contains("HDR10ST2084", game.GetWindows()[0].Title, StringComparison.Ordinal);

        // The other examples have their size and colors again, also when the window was HDR
        game.Press(KeyboardKey.Number2);
        var next = game.TakeScreenshot();
        Assert.Equal((640, 480), (next.Width, next.Height));
        game.Press(KeyboardKey.Number1);
        AssertColor(toneMaps[0].Wall, game.TakeScreenshot(), (100, 220), 3);
    }

    [Fact]
    public void CustomSampling()
    {
        using var game = Start("CustomSampling");
        var first = game.TakeScreenshot();
        AssertColor(new Rgba8U(153, 229, 80, 255), first, (170, 225));
        AssertColor(Black, first, (310, 255));
        AssertColor(Black, first, (30, 255));

        // Each is the average of 5 pixels, which are green or black: 5 of them are green, then 2, and then 1
        game.Press(KeyboardKey.Right);
        var mixed = game.TakeScreenshot();
        AssertColor(new Rgba8U(153, 229, 80, 255), mixed, (170, 225));
        AssertColor(new Rgba8U(61, 92, 32, 255), mixed, (310, 45));
        AssertColor(new Rgba8U(31, 46, 16, 255), mixed, (30, 225));
        game.Press(KeyboardKey.Left);
        Assert.Equal(0, first.CountDifferentPixels(game.TakeScreenshot()));
    }

    [Fact]
    public void TextureTypeTest()
    {
        using var game = Start("TextureTypeTest");
        var first = game.TakeScreenshot();

        // Four images and their smaller versions, and the copy of both
        for (var left = 0; left <= 256; left += 256)
        {
            AssertColor(new Rgba8U(242, 101, 34, 255), first, (left + 20, 20));
            AssertColor(new Rgba8U(125, 167, 217, 255), first, (left + 90, 20));
            AssertColor(new Rgba8U(60, 184, 120, 255), first, (left + 20, 90));
            AssertColor(new Rgba8U(246, 152, 157, 255), first, (left + 90, 90));
            AssertColor(new Rgba8U(223, 93, 31, 255), first, (left + 140, 10));
            AssertColor(new Rgba8U(125, 168, 218, 255), first, (left + 170, 10));
            AssertColor(new Rgba8U(53, 163, 106, 255), first, (left + 140, 50));
            AssertColor(new Rgba8U(255, 161, 166, 255), first, (left + 170, 50));
        }

        string[] types = ["2D", "2D array", "3D", "cube", "cube array"];
        foreach (var source in types)
        {
            foreach (var destination in types)
            {
                Assert.Equal($"(32) TextureTypeTest: {source} to {destination} (Left and Right), downloads are the same", game.GetWindows()[0].Title);
                Assert.Equal(0, first.CountDifferentPixels(game.TakeScreenshot()));
                game.Press(KeyboardKey.Right);
            }

            game.Press(KeyboardKey.Left);
        }
    }

    [Fact]
    public void CompressedTextures()
    {
        using var game = Start("CompressedTextures");
        var firstTitle = game.GetWindows()[0].Title;
        var supportedCount = 0;
        for (var i = 0; i < 26; i++)
        {
            var title = game.GetWindows()[0].Title;
            var path = title.Split(' ')[2].TrimEnd(',');
            var screenshot = game.TakeScreenshot();
            AssertColor(Rgba8U.White, screenshot, Center);
            if (title.Contains("doesn't have", StringComparison.Ordinal))
            {
                AssertColor(Rgba8U.White, screenshot, (20, 20));
            }
            else
            {
                supportedCount++;
                Assert.Contains("downloads are the same", title, StringComparison.Ordinal);

                // The color around the animal. BC4 only has red, and BC5 only has red and green
                var background = path switch
                {
                    "bcn/BC4.dds" => Rgba8U.Red,
                    "bcn/BC5.dds" => new Rgba8U(255, 54, 0, 255),
                    _ when path.StartsWith("bcn", StringComparison.Ordinal) => new Rgba8U(255, 53, 6, 255),
                    _ => new Rgba8U(255, 127, 39, 255)
                };
                AssertColor(background, screenshot, (20, 20), 4);
                Assert.InRange(screenshot.GetPixel(120, 90).R, 0, 100);
                Assert.Equal(0, screenshot.Crop(0, 0, 256, 256).CountDifferentPixels(screenshot.Crop(384, 0, 256, 256)));
            }

            game.Press(KeyboardKey.Right);
        }

        Assert.Equal(firstTitle, game.GetWindows()[0].Title);

        // Every GPU has all of one kind
        Assert.InRange(supportedCount, 12, 26);
    }

    [Fact]
    public void DrawIndirect()
    {
        using var game = Start("DrawIndirect");
        var screenshot = game.TakeScreenshot();

        // The square
        AssertColor(new Rgba8U(247, 215, 223, 255), screenshot, (20, 60));
        AssertColor(new Rgba8U(127, 111, 239, 255), screenshot, (320, 30));
        AssertColor(new Rgba8U(8, 24, 223, 255), screenshot, (620, 60));

        // The triangles on the left and the right, which are mirrored
        AssertColor(new Rgba8U(191, 32, 32, 255), screenshot, (160, 120));
        AssertColor(new Rgba8U(42, 170, 43, 255), screenshot, (80, 400));
        AssertColor(new Rgba8U(42, 42, 171, 255), screenshot, (240, 400));
        AssertColor(new Rgba8U(191, 32, 32, 255), screenshot, (480, 120));
        AssertColor(new Rgba8U(42, 43, 170, 255), screenshot, (400, 400));
        AssertColor(new Rgba8U(42, 171, 42, 255), screenshot, (560, 400));
    }

    [Fact]
    public void CopyAndReadback()
    {
        using var game = Start("CopyAndReadback");
        Assert.Equal("(17) CopyAndReadback: the texture's copy is the same, the buffer's copy is the same", game.GetWindows()[0].Title);

        var screenshot = game.TakeScreenshot();
        AssertColor(new Rgba8U(153, 229, 80, 255), screenshot, (170, 112));
        AssertColor(Black, screenshot, (150, 127));
        Assert.Equal(0, screenshot.Crop(0, 0, 320, 240).CountDifferentPixels(screenshot.Crop(320, 0, 320, 240)));

        // Each of the 8 by 8 pixels below is the average of 2 by 2 in the image
        for (var row = 0; row < 8; row++)
        {
            for (var column = 0; column < 8; column++)
            {
                var sum = Vector3.Zero;
                for (var i = 0; i < 4; i++)
                {
                    var pixel = screenshot.GetPixel((column * 40) + (i % 2 * 20) + 10, (row * 30) + (i / 2 * 15) + 7);
                    sum += new Vector3(pixel.R, pixel.G, pixel.B);
                }

                var average = sum / 4;
                AssertColor(new Rgba8U((byte)average.X, (byte)average.Y, (byte)average.Z, 255), screenshot, (160 + (column * 40) + 20, 240 + (row * 30) + 15));
            }
        }
    }

    [Fact]
    public void CopyConsistency()
    {
        using var game = Start("CopyConsistency");
        var screenshot = game.TakeScreenshot();

        // The second image has the opposite colors of the first one. Both have the same see-through corners
        AssertColor(new Rgba8U(153, 229, 80, 255), screenshot, (170, 225));
        AssertColor(Black, screenshot, (150, 255));
        AssertColor(Black, screenshot, (10, 15));
        AssertColor(new Rgba8U(102, 26, 175, 255), screenshot, (490, 225));
        AssertColor(Rgba8U.White, screenshot, (470, 255));
        AssertColor(Black, screenshot, (330, 15));
    }

    [Fact]
    public void TriangleMSAA()
    {
        using var game = Start("TriangleMSAA");
        var first = game.TakeScreenshot();
        var titles = new List<string>();
        do
        {
            var title = game.GetWindows()[0].Title;
            titles.Add(title);
            var screenshot = game.TakeScreenshot();
            AssertColor(new Rgba8U(32, 32, 191, 255), screenshot, Center);
            AssertColor(Rgba8U.White, screenshot, (40, 60));

            // The top of the triangle covers none of the one sample, and some of the others
            var top = title switch
            {
                "(20) TriangleMSAA: samples per pixel: 1 (Left and Right)" => Rgba8U.White,
                "(20) TriangleMSAA: samples per pixel: 2 (Left and Right)" => new Rgba8U(223, 223, 255, 255),
                "(20) TriangleMSAA: samples per pixel: 4 (Left and Right)" => new Rgba8U(175, 175, 255, 255),
                _ => screenshot.GetPixel(320, 0)
            };
            AssertColor(top, screenshot, (320, 0));
            game.Press(KeyboardKey.Right);
        }
        while (game.GetWindows()[0].Title != titles[0]);

        // Every GPU can do 4
        Assert.Contains("(20) TriangleMSAA: samples per pixel: 4 (Left and Right)", titles);
        Assert.Equal(0, first.CountDifferentPixels(game.TakeScreenshot()));
        game.Press(KeyboardKey.Left);
        Assert.Equal(titles[^1], game.GetWindows()[0].Title);
    }

    [Fact]
    public void WindowResize()
    {
        using var game = Start("WindowResize");
        AssertTriangle(game.TakeScreenshot(), 0, 0, 640, 480);

        game.Press(KeyboardKey.Right);
        game.Press(KeyboardKey.Right);
        game.Press(KeyboardKey.Left);
        var screenshot = game.TakeScreenshot();
        Assert.Equal((1280, 720), (screenshot.Width, screenshot.Height));
        AssertTriangle(screenshot, 0, 0, 1280, 720);

        // The other examples have the first size again
        game.Press(KeyboardKey.Number2);
        screenshot = game.TakeScreenshot();
        Assert.Equal((640, 480), (screenshot.Width, screenshot.Height));
    }

    [Fact]
    public void BlitMirror()
    {
        using var game = Start("BlitMirror");
        var screenshot = game.TakeScreenshot();

        // The image has 16 by 16 pixels. The ravioli's nose is one black pixel next to its center, with its skin around it
        (int X, int Y)[] centerPixels = [(7, 8), (8, 8), (7, 7), (8, 7)];
        for (var quarter = 0; quarter < 4; quarter++)
        {
            var (left, top) = (quarter % 2 * 320, quarter / 2 * 240);
            for (var i = 0; i < centerPixels.Length; i++)
            {
                var position = (left + (centerPixels[i].X * 20) + 10, top + (centerPixels[i].Y * 15) + 7);
                AssertColor(i == quarter ? Black : new Rgba8U(153, 229, 80, 255), screenshot, position);
            }
        }
    }

    [Fact]
    public void GenerateMipmaps()
    {
        using var game = Start("GenerateMipmaps");
        var screenshot = game.TakeScreenshot();

        // 8 by 8 pixels, and each is the average of 4 by 4 in the image, which is orange with black lines
        AssertColor(new Rgba8U(242, 101, 34, 255), screenshot, (40, 30));
        AssertColor(new Rgba8U(182, 76, 26, 255), screenshot, (200, 90), 3);
        AssertColor(new Rgba8U(197, 82, 28, 255), screenshot, (440, 150), 3);
        AssertColor(new Rgba8U(212, 88, 30, 255), screenshot, (120, 210), 3);
        AssertColor(new Rgba8U(182, 76, 26, 255), screenshot, (161, 61), 3);
        AssertColor(new Rgba8U(182, 76, 26, 255), screenshot, (238, 118), 3);
    }

    [Fact]
    public void SpriteBatches()
    {
        // Both have the same random sprites, and make the same vertices in other ways
        using var computeGame = Start("ComputeSpriteBatch");
        using var pullGame = Start("PullSpriteBatch");
        var computeScreenshot = computeGame.TakeScreenshot();
        var pullScreenshot = pullGame.TakeScreenshot();
        Assert.InRange(computeScreenshot.CountDifferentPixels(pullScreenshot, 2), 0, 100);
        Assert.InRange(CountNotBlack(pullScreenshot), 150_000, 640 * 480);

        // Others in the next frame
        pullGame.Step();
        Assert.InRange(pullScreenshot.CountDifferentPixels(pullGame.TakeScreenshot(), 2), 50_000, 640 * 480);
    }

    [Fact]
    public void Bloom()
    {
        using var game = Start("Bloom");
        var withGlow = game.TakeScreenshot();
        Assert.Equal((512, 768), (withGlow.Width, withGlow.Height));

        // Wider
        game.Press(KeyboardKey.Right);
        Assert.NotEqual(0, withGlow.CountDifferentPixels(game.TakeScreenshot(), 2));

        // Without the glow, there's only the photo. It can't be less than nothing
        for (var i = 0; i < 12; i++)
        {
            game.Press(KeyboardKey.Down);
        }

        var withoutGlow = game.TakeScreenshot();
        AssertColor(new Rgba8U(152, 98, 27, 255), withoutGlow, (100, 220));
        AssertColor(new Rgba8U(231, 124, 35, 255), withoutGlow, (180, 520));
        AssertColor(new Rgba8U(173, 84, 25, 255), withoutGlow, (420, 460));
        Assert.True(GetBrightness(withGlow) > GetBrightness(withoutGlow), "The glow doesn't make it brighter");
        game.Press(KeyboardKey.Up);
        Assert.NotEqual(0, withoutGlow.CountDifferentPixels(game.TakeScreenshot(), 2));

        // The other examples have their size again
        game.Press(KeyboardKey.Number2);
        var next = game.TakeScreenshot();
        Assert.Equal((640, 480), (next.Width, next.Height));
    }

    [Fact]
    public void UploadStride()
    {
        using var game = Start("UploadStride");
        var screenshot = game.TakeScreenshot();
        var firstSlice = screenshot.Crop(0, 0, 320, 240);
        foreach (var (left, top) in ((int, int)[])[(0, 0), (320, 0), (0, 240), (320, 240)])
        {
            // Pixel (20, 4) of the image's 32 by 32 is in a black line, and (4, 4) and (28, 28) aren't
            AssertColor(Black, screenshot, (left + 205, top + 33));
            AssertColor(new Rgba8U(242, 101, 34, 255), screenshot, (left + 45, top + 33));
            AssertColor(new Rgba8U(242, 101, 34, 255), screenshot, (left + 285, top + 213));
            Assert.Equal(0, firstSlice.CountDifferentPixels(screenshot.Crop(left, top, 320, 240)));
        }
    }

    [Fact]
    public void Texture2DArray()
    {
        using var game = Start("Texture2DArray");
        var screenshot = game.TakeScreenshot();

        // The second image has the opposite colors of the first one
        AssertColor(new Rgba8U(153, 229, 80, 255), screenshot, (340, 225));
        AssertColor(new Rgba8U(102, 26, 175, 255), screenshot, (340, 345));
    }

    [Fact]
    public void Cubemap()
    {
        using var game = Start("Cubemap");
        AssertCubeSides(game, Rgba8U.Cyan, Rgba8U.Lime, Rgba8U.Red, Rgba8U.Blue, Rgba8U.Yellow);
        game.Press(KeyboardKey.Right);
        AssertCubeSides(game, Rgba8U.Magenta, Rgba8U.Red, Rgba8U.Lime, Rgba8U.Blue, Rgba8U.Yellow);
    }

    [Fact]
    public void Blit2DArray()
    {
        using var game = Start("Blit2DArray");
        var screenshot = game.TakeScreenshot();

        AssertColor(new Rgba8U(153, 229, 80, 255), screenshot, (170, 225));
        AssertColor(new Rgba8U(102, 26, 175, 255), screenshot, (170, 345));
        Assert.NotEqual(0, screenshot.Crop(0, 0, 320, 480).CountDifferentPixels(screenshot.Crop(320, 0, 320, 480), 10));

        // Each of the copy's 8 by 8 pixels is the average of 2 by 2 in the image on the left
        for (var row = 0; row < 8; row++)
        {
            for (var column = 0; column < 8; column++)
            {
                var sum = Vector3.Zero;
                for (var i = 0; i < 4; i++)
                {
                    var pixel = screenshot.GetPixel((column * 40) + (i % 2 * 20) + 10, (row * 60) + (i / 2 * 30) + 15);
                    sum += new Vector3(pixel.R, pixel.G, pixel.B);
                }

                var average = sum / 4;
                AssertColor(new Rgba8U((byte)average.X, (byte)average.Y, (byte)average.Z, 255), screenshot, (320 + (column * 40) + 20, (row * 60) + 30));
            }
        }
    }

    [Fact]
    public void BlitCube()
    {
        using var game = Start("BlitCube");
        var orange = new Rgba8U(242, 101, 34, 255);
        var blue = new Rgba8U(125, 167, 217, 255);
        var green = new Rgba8U(60, 184, 120, 255);
        var pink = new Rgba8U(246, 152, 157, 255);
        AssertCubeSides(game, new Rgba8U(255, 248, 153, 255), blue, orange, green, pink);

        // The right end of its mouth is higher than the left one
        AssertColor(Black, game.TakeScreenshot(), (466, 240));
        AssertColor(new Rgba8U(255, 248, 153, 255), game.TakeScreenshot(), (200, 230));
        game.Press(KeyboardKey.Left);
        AssertCubeSides(game, new Rgba8U(189, 140, 191, 255), orange, blue, green, pink);
    }

    [Fact]
    public void Latency()
    {
        using var game = Start("Latency");

        // The mouse is at the window's corner, and the image doesn't go over the edge
        Assert.Equal(0, CountNotBlack(game.TakeScreenshot()));
        game.MoveMouse(100, 200);
        game.Step();
        AssertLatencyImage(game.TakeScreenshot(), 100, 200);

        // The last position where all of the image is in the window, and the next one
        game.MoveMouse(633, 453);
        game.Step();
        AssertLatencyImage(game.TakeScreenshot(), 633, 453);
        game.MoveMouse(633, 454);
        game.Step();
        Assert.Equal(0, CountNotBlack(game.TakeScreenshot()));

        // The example moves it one pixel in each frame, and only to the side.
        game.MoveMouse(100, 200);
        game.Step();
        game.KeyDown(KeyboardKey.Right);
        game.Step();
        AssertLatencyImage(game.TakeScreenshot(), 1, 200);
        game.Step(9);
        AssertLatencyImage(game.TakeScreenshot(), 10, 200);
        game.KeyUp(KeyboardKey.Right);

        // From the right back to the left
        game.Step(622);
        AssertLatencyImage(game.TakeScreenshot(), 632, 200);
        game.Step();
        AssertLatencyImage(game.TakeScreenshot(), 1, 200);

        // It stays where the example moved it
        game.Press(KeyboardKey.Left);
        game.Step(5);
        AssertLatencyImage(game.TakeScreenshot(), 1, 200);

        foreach (var count in (int[])[2, 3, 1, 2])
        {
            Assert.Contains($"{count} frames in flight", game.GetWindows()[0].Title, StringComparison.Ordinal);
            game.Press(KeyboardKey.Down);
        }

        // A hidden window only remembers that it should be full screen
        Assert.Contains("in a window", game.GetWindows()[0].Title, StringComparison.Ordinal);
        game.Press(KeyboardKey.Up);
        Assert.Contains("full screen", game.GetWindows()[0].Title, StringComparison.Ordinal);
        game.Press(KeyboardKey.Up);
        Assert.Contains("in a window", game.GetWindows()[0].Title, StringComparison.Ordinal);
    }

    [Fact]
    public void DepthSampler()
    {
        using var game = Start("DepthSampler");
        StepToOneSecond(game);
        var screenshot = game.TakeScreenshot();

        // Through the cube from left to right, with a white and a black line around it
        (int X, Rgba8U Color)[] row =
        [
            (210, new Rgba8U(51, 128, 102, 255)),
            (214, Rgba8U.White),
            (218, Black),
            (222, Rgba8U.Yellow),
            (398, Rgba8U.Lime),
            (402, Black),
            (406, Rgba8U.White),
            (410, new Rgba8U(51, 128, 102, 255))
        ];
        foreach (var (x, color) in row)
        {
            AssertColor(color, screenshot, (x, 250));
        }

        AssertColor(Rgba8U.Blue, screenshot, (320, 200));
    }

    [Fact]
    public void DepthArray()
    {
        using var game = Start("DepthArray");
        StepToOneSecond(game);
        var screenshot = game.TakeScreenshot();

        // Each layer has a cube in one of its quarters, from its own camera
        AssertColor(new Rgba8U(110, 110, 110, 255), screenshot, (160, 120));
        AssertColor(new Rgba8U(162, 162, 162, 255), screenshot, (160, 90));
        AssertColor(new Rgba8U(77, 77, 77, 255), screenshot, (480, 360));
        AssertColor(new Rgba8U(122, 122, 122, 255), screenshot, (480, 330));
        AssertColor(Rgba8U.White, screenshot, (480, 120));
        AssertColor(Rgba8U.White, screenshot, (160, 360));
    }

    [Fact]
    public void KeysGoToTheOtherExamples()
    {
        using var game = Start("1");
        var titles = new HashSet<string>();
        for (var i = 0; i < 35; i++)
        {
            titles.Add(game.GetWindows()[0].Title.Split(':')[0]);
            game.Press(KeyboardKey.Number2);
        }

        Assert.Equal(35, titles.Count);
        Assert.Equal("(1) ClearScreen", game.GetWindows()[0].Title);
        game.Press(KeyboardKey.Number1);
        Assert.StartsWith("(35) UploadStride", game.GetWindows()[0].Title, StringComparison.Ordinal);
        game.KeyDown(KeyboardKey.Escape);
        game.Step();
        Assert.Equal(0, game.WaitForExit());
    }

    private static GameDriver Start(string name)
    {
        Games.SkipWithoutGpu();
        var path = Games.GetPath("Examples.SDL.Gpu");
        Games.CookExamples();
        var game = GameDriver.Start(path, new GameDriverOptions { Arguments = [name] });
        game.Step();
        return game;
    }

    private static GameImage TakeScreenshot(GameDriver game, GameWindow window)
    {
        game.WindowId = window.Id;
        return game.TakeScreenshot();
    }

    private static void StepToOneSecond(GameDriver game)
    {
        // Start steps once
        Assert.Equal(1, (game.FrameTime * 60).TotalSeconds, 0.001);
        game.Step(59);
    }

    private static void AssertCubeSides(
        GameDriver game,
        Rgba8U center,
        Rgba8U left,
        Rgba8U right,
        Rgba8U top,
        Rgba8U bottom)
    {
        var screenshot = game.TakeScreenshot();
        AssertColor(center, screenshot, Center);
        AssertColor(left, screenshot, (60, 240));
        AssertColor(right, screenshot, (580, 240));
        AssertColor(top, screenshot, (320, 5));
        AssertColor(bottom, screenshot, (320, 475));
    }

    // Eight stripes, whose second one is at the mouse
    private static void AssertLatencyImage(
        GameImage screenshot,
        int mouseX,
        int mouseY)
    {
        Assert.Equal(8 * 32, CountNotBlack(screenshot));
        AssertColor(new Rgba8U(94, 94, 94, 255), screenshot, (mouseX - 1, mouseY - 5));
        AssertColor(Rgba8U.White, screenshot, (mouseX, mouseY));
        AssertColor(new Rgba8U(40, 107, 229, 255), screenshot, (mouseX + 6, mouseY + 26));
    }

    // There are six, and then the first one again
    private static void AssertSamplers(GameDriver game)
    {
        var screenshots = new List<GameImage>();
        for (var i = 0; i < 6; i++)
        {
            screenshots.Add(game.TakeScreenshot());
            game.Press(KeyboardKey.Right);
        }

        Assert.Equal(0, screenshots[0].CountDifferentPixels(game.TakeScreenshot()));
        Assert.NotEqual(0, screenshots[0].CountDifferentPixels(screenshots[1]));
        Assert.NotEqual(0, screenshots[0].CountDifferentPixels(screenshots[2]));
        Assert.NotEqual(0, screenshots[1].CountDifferentPixels(screenshots[3]));
    }

    // Red at its bottom left, green at its bottom right, and blue at its top
    private static void AssertTriangle(
        GameImage screenshot,
        int x,
        int y,
        int width,
        int height)
    {
        AssertColor(new Rgba8U(64, 64, 128, 255), screenshot, (x + (width / 2), y + (height / 2)), 5);
        AssertColor(Black, screenshot, (x + (width / 10), y + (height / 10)));
        AssertColor(Black, screenshot, (x + (width * 9 / 10), y + (height / 10)));
        var bottom = y + (height * 9 / 10);
        var left = screenshot.GetPixel(x + (width / 10), bottom);
        Assert.True(left.R > 200 && left.G < 50 && left.B < 50, $"{left} isn't red");
        var right = screenshot.GetPixel(x + (width * 9 / 10), bottom);
        Assert.True(right.G > 200 && right.R < 50 && right.B < 50, $"{right} isn't green");
    }

    private static void AssertColor(
        Rgba8U expected,
        GameImage screenshot,
        (int X, int Y) position,
        int tolerance = 2)
    {
        var actual = screenshot.GetPixel(position.X, position.Y);
        int[] differences = [expected.R - actual.R, expected.G - actual.G, expected.B - actual.B, expected.A - actual.A];
        Assert.True(differences.All(difference => Math.Abs(difference) <= tolerance), $"At {position}: {actual}, not {expected}");
    }

    private static void AssertNotBlack(GameImage screenshot, (int X, int Y) position)
    {
        Assert.False(IsBlack(screenshot, position), $"Nothing at {position}");
    }

    private static bool IsBlack(GameImage screenshot, (int X, int Y) position)
    {
        return screenshot.GetPixel(position.X, position.Y) == Black;
    }

    private static long GetBrightness(GameImage screenshot)
    {
        var sum = 0L;
        foreach (var value in screenshot.Pixels.Span)
        {
            sum += value;
        }

        return sum;
    }

    private static int CountNotBlack(GameImage screenshot)
    {
        var count = 0;
        for (var y = 0; y < screenshot.Height; y++)
        {
            for (var x = 0; x < screenshot.Width; x++)
            {
                count += IsBlack(screenshot, (x, y)) ? 0 : 1;
            }
        }

        return count;
    }
}
