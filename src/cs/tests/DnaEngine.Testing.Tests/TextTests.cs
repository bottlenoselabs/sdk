// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;
using static bottlenoselabs.SDL.Interop;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed unsafe class TextTests
{
    [Fact]
    public void TextIsWhereSdlTtfDrawsIt()
    {
        var screenshot = TakeScreenshot();
        var expected = DrawWithSdlTtf(TextScene.PlainString, TextScene.Size);
        var position = TextScene.PlainPosition;

        const int Margin = 8;
        var expectedTotal = 0f;
        var actualTotal = 0f;
        var expectedCenter = Vector2.Zero;
        var actualCenter = Vector2.Zero;
        var differenceTotal = 0f;
        for (var y = -Margin; y < expected.Height + Margin; y++)
        {
            for (var x = -Margin; x < expected.Width + Margin; x++)
            {
                var pixel = new Vector2(x, y);
                var expectedCoverage = expected.GetCoverage(x, y);
                var actualCoverage = screenshot.GetPixel((int)position.X + x, (int)position.Y + y).R / 255f;
                expectedTotal += expectedCoverage;
                actualTotal += actualCoverage;
                expectedCenter += pixel * expectedCoverage;
                actualCenter += pixel * actualCoverage;
                differenceTotal += MathF.Abs(actualCoverage - expectedCoverage);
            }
        }

        expectedCenter /= expectedTotal;
        actualCenter /= actualTotal;

        Assert.True(expectedTotal > 1000, $"SDL_ttf drew {expectedTotal} pixels");
        var centerOffset = actualCenter - expectedCenter;
        Assert.True(
            centerOffset.X is >= 0 and < 1 && MathF.Abs(centerOffset.Y) < 0.1f,
            $"The text's center is {centerOffset} from SDL_ttf's: at {actualCenter}, and SDL_ttf's at {expectedCenter}");
        Assert.True(MathF.Abs(actualTotal - expectedTotal) / expectedTotal < 0.05f, $"The text covers {actualTotal} pixels, and SDL_ttf's {expectedTotal}");
        Assert.True(differenceTotal / expectedTotal < 0.25f, $"The pixels differ by {differenceTotal} in all, of {expectedTotal}");
    }

    [Fact]
    public void CapitalsAreTheCapHeightHighOnTheBaseline()
    {
        using var game = StartGame();
        game.Step(2);
        var measures = game.SendCommand("measures").Split(' ').Select(value => float.Parse(value, CultureInfo.InvariantCulture)).ToArray();
        var screenshot = game.TakeScreenshot();

        var (baseline, capHeight) = (TextScene.PlainPosition.Y + measures[0], measures[1]);
        var inkRows = Enumerable.Range(0, (int)TextScene.StyledPosition.Y - 8)
            .Where(y => Enumerable.Range(0, TextScene.WorldLeft).Any(x => screenshot.GetPixel(x, y).R >= 128))
            .ToArray();

        Assert.NotEmpty(inkRows);
        Assert.Equal(baseline - capHeight, inkRows[0], 1f);
        Assert.Equal(baseline, inkRows[^1] + 1, 1f);
    }

    [Fact]
    public void AFontCanDrawTheCharactersThatWereCooked()
    {
        using var game = StartGame();
        game.Step();

        Assert.Equal("true", game.SendCommand("can-draw", TextScene.PlainString));
        Assert.Equal("true", game.SendCommand("can-draw", "Ä 1 + 1 = 2\n"));
        Assert.Equal("false", game.SendCommand("can-draw", "10 €"));
        Assert.Equal("false", game.SendCommand("can-draw", "Łukasz"));
    }

    [Fact]
    public void TextHasItsOutlineAndShadow()
    {
        var screenshot = TakeScreenshot();
        var white = new Center();
        var red = new Center();
        var blue = new Center();
        var whitePixels = new HashSet<(int X, int Y)>();
        var redPixels = new List<(int X, int Y)>();
        for (var y = (int)TextScene.StyledPosition.Y - 8; y < screenshot.Height; y++)
        {
            for (var x = 0; x < TextScene.WorldLeft; x++)
            {
                var pixel = screenshot.GetPixel(x, y);
                var position = new Vector2(x, y);
                if (pixel is { R: > 240, G: > 240, B: > 240 })
                {
                    white.Add(position);
                    whitePixels.Add((x, y));
                }
                else if (pixel is { R: > 240, G: < 16, B: < 16 })
                {
                    red.Add(position);
                    redPixels.Add((x, y));
                }
                else if (pixel is { R: < 16, G: < 16, B: > 64 })
                {
                    blue.Add(position);
                }
            }
        }

        Assert.True(white.Count > 500, $"{white.Count} pixels are the text's");
        Assert.True(red.Count > 500, $"{red.Count} pixels are the outline's");
        Assert.True(blue.Count > 200, $"{blue.Count} pixels are the shadow's");

        var outlineWidth = (int)MathF.Ceiling(TextScene.Style.OutlineWidth * TextScene.Size) + 1;
        var awayFromGlyphs = redPixels.Where(pixel => !IsNear(whitePixels, pixel, outlineWidth)).ToList();
        Assert.True(awayFromGlyphs.Count == 0, $"{awayFromGlyphs.Count} pixels of the outline are more than {outlineWidth} from the glyphs, such as {awayFromGlyphs.FirstOrDefault()}");
        var shadowOffset = blue.Value - white.Value;
        Assert.True(shadowOffset is { X: > 2, Y: > 2 }, $"The shadow is {shadowOffset} from the text");
    }

    [Fact]
    public void TextInTheWorldIsUprightAndInPerspective()
    {
        var screenshot = TakeScreenshot();
        var rows = new int[screenshot.Height];
        var left = int.MaxValue;
        var right = 0;
        var top = int.MaxValue;
        var bottom = 0;
        for (var y = 0; y < screenshot.Height; y++)
        {
            for (var x = TextScene.WorldLeft; x < screenshot.Width; x++)
            {
                if (screenshot.GetPixel(x, y).R > 128)
                {
                    rows[y]++;
                    (left, right) = (Math.Min(left, x), Math.Max(right, x));
                    (top, bottom) = (Math.Min(top, y), Math.Max(bottom, y));
                }
            }
        }

        var height = bottom - top + 1;
        Assert.True(height is > 24 and < 34, $"The letter is {height} pixels high, from {top} to {bottom}");
        Assert.True(Math.Abs(((top + bottom) / 2f) - (screenshot.Height / 2f)) < 8, $"The letter is from {top} to {bottom}");
        Assert.True(right > left, "The letter isn't there");

        var topRows = rows.Skip(top).Take(height / 4).Sum();
        var bottomRows = rows.Skip(bottom + 1 - (height / 4)).Take(height / 4).Sum();
        Assert.True(bottomRows > topRows * 2, $"The bottom of the letter has {bottomRows} pixels, and its top {topRows}");
    }

    [Fact]
    public void FramesMakeNoGarbage()
    {
        using var game = StartGame();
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

    private static long GetAllocated(GameDriver game)
    {
        return long.Parse(game.SendCommand("allocated"), CultureInfo.InvariantCulture);
    }

    private static bool IsNear(
        HashSet<(int X, int Y)> pixels,
        (int X, int Y) pixel,
        int distance)
    {
        for (var y = -distance; y <= distance; y++)
        {
            for (var x = -distance; x <= distance; x++)
            {
                if (pixels.Contains((pixel.X + x, pixel.Y + y)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static GameImage TakeScreenshot()
    {
        using var game = StartGame();
        game.Step(2);
        return game.TakeScreenshot();
    }

    private static GameDriver StartGame()
    {
        Games.SkipWithoutGpu();
        var assetsDirectory = Games.CookFont();
        var path = Games.GetPath("DnaEngine.Testing.Tests.Game");
        return GameDriver.Start(path, new GameDriverOptions { Arguments = ["text", assetsDirectory] });
    }

    private static Coverage DrawWithSdlTtf(string value, float size)
    {
        Assert.True(TryInitialize(), "The native SDL_ttf library doesn't load");
        Assert.True(TTF_Init());
        var path = Marshal.StringToCoTaskMemUTF8(Path.Combine(AppContext.BaseDirectory, "Assets", "KenVectorFuture.ttf"));
        var font = TTF_OpenFont((CString)path, size);
        Marshal.FreeCoTaskMem(path);
        Assert.True(font != null, CString.ToString(SDL_GetError()));
        TTF_SetFontHinting(font, TTF_HintingFlags.TTF_HINTING_NONE);

        var bytes = Encoding.UTF8.GetBytes(value);
        SDL_Surface* surface;
        fixed (byte* pointer = bytes)
        {
            surface = TTF_RenderText_Blended(font, pointer, (ulong)bytes.Length, new SDL_Color { r = 255, g = 255, b = 255, a = 255 });
        }

        Assert.True(surface != null, CString.ToString(SDL_GetError()));
        var coverage = new Coverage(surface->w, surface->h);
        for (var y = 0; y < surface->h; y++)
        {
            for (var x = 0; x < surface->w; x++)
            {
                byte red, green, blue, alpha;
                Assert.True(SDL_ReadSurfacePixel(surface, x, y, &red, &green, &blue, &alpha));
                coverage.Set(x, y, alpha / 255f);
            }
        }

        SDL_DestroySurface(surface);
        TTF_CloseFont(font);
        TTF_Quit();
        return coverage;
    }

    private sealed class Coverage(int width, int height)
    {
        private readonly float[] _values = new float[width * height];

        public int Width => width;

        public int Height => height;

        public float GetCoverage(int x, int y)
        {
            var isInside = x >= 0 && y >= 0 && x < width && y < height;
            return isInside ? _values[(y * width) + x] : 0;
        }

        public void Set(
            int x,
            int y,
            float value)
        {
            _values[(y * width) + x] = value;
        }
    }

    private sealed class Center
    {
        private Vector2 _total;

        public int Count { get; private set; }

        public Vector2 Value => _total / Count;

        public void Add(Vector2 position)
        {
            _total += position;
            Count++;
        }
    }
}
