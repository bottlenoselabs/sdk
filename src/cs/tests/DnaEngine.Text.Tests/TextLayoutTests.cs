// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using bottlenoselabs.Bindings.Runtime;
using static bottlenoselabs.SDL.Interop;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text.Tests;

/// <summary>
///     Where texts put the glyphs of a font's atlas: where SDL_ttf lays them out.
/// </summary>
public sealed unsafe class TextLayoutTests : IDisposable
{
    // SDL_ttf places glyphs on whole pixels of the layout
    private const float OnePixel = 1 / TextLayout.Size;

    private readonly bool _isInitialized;
    private readonly TTF_Font* _font;

    public TextLayoutTests()
    {
        var libraryFileName = OperatingSystem.IsWindows() ? "SDL3_ttf.dll" : OperatingSystem.IsMacOS() ? "libSDL3_ttf.dylib" : "libSDL3_ttf.so";
        Assert.SkipUnless(
            File.Exists(Path.Combine(AppContext.BaseDirectory, libraryFileName)),
            "Needs the native SDL and SDL_ttf libraries: run ext/build-sdl.sh and ext/build-ttf.sh");
        Assert.True(TryInitialize());
        _isInitialized = TTF_Init();
        Assert.True(_isInitialized);

        var path = Marshal.StringToCoTaskMemUTF8(Path.Combine(AppContext.BaseDirectory, "Assets", "KenVectorFuture.ttf"));
        _font = TTF_OpenFont((CString)path, TextLayout.Size);
        Marshal.FreeCoTaskMem(path);
        Assert.True(_font != null, CString.ToString(SDL_GetError()));
        TextLayout.SetUp(_font);
    }

    public void Dispose()
    {
        if (_font != null)
        {
            TTF_CloseFont(_font);
        }

        if (_isInitialized)
        {
            TTF_Quit();
        }
    }

    [Fact]
    public void GlyphsFollowEachOtherOnTheBaseline()
    {
        var pens = LayOutPens("AAAA");

        Assert.Equal(4, pens.Length);
        Assert.Equal(0, pens[0].X);
        Assert.Equal(TTF_GetFontAscent(_font) * OnePixel, pens[0].Y);
        var advance = GetAdvance('A');
        for (var i = 1; i < pens.Length; i++)
        {
            Assert.Equal(pens[0].Y, pens[i].Y);
            Assert.Equal(advance, pens[i].X - pens[i - 1].X, OnePixel);
        }
    }

    [Fact]
    public void LinesAreALineSkipApart()
    {
        var pens = LayOutPens("A\nA\nA");

        Assert.Equal(3, pens.Length);
        var lineSkip = TTF_GetFontLineSkip(_font) * OnePixel;
        Assert.All(pens, pen => Assert.Equal(0, pen.X));
        Assert.Equal(lineSkip, pens[1].Y - pens[0].Y, OnePixel);
        Assert.Equal(lineSkip, pens[2].Y - pens[1].Y, OnePixel);
    }

    [Theory]
    // In this font, these start left of where they are on the baseline
    [InlineData("ÏA")]
    [InlineData("£Ð")]
    public void TextsStartWhereTheirInkDoes(string value)
    {
        var pens = LayOutPens(value);

        // SDL_ttf moves the text to the right, so the first glyph isn't cut off
        int left;
        Assert.True(TTF_GetGlyphMetrics(_font, value[0], &left, null, null, null, null));
        Assert.True(left < 0);
        Assert.Equal(-left * OnePixel, pens[0].X);
        Assert.Equal(GetAdvance(value[0]), pens[1].X - pens[0].X, OnePixel);
    }

    [Fact]
    public void TheSizeIsSdlTtfsInEms()
    {
        var text = CreateText("AA\nA");
        int width, height;
        Assert.True(TTF_GetTextSize(text, &width, &height));

        var size = TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], []);
        TTF_DestroyText(text);

        Assert.Equal(new Vector2(width, height) * OnePixel, size);
    }

    [Fact]
    public void GlyphsThatArentInTheAtlasAreLeftOut()
    {
        var text = CreateText("AB");
        var missingGlyphs = new List<int>();
        TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], missingGlyphs);
        var glyphs = new Dictionary<int, GpuFontGlyph> { [missingGlyphs[0]] = CreateGlyph(missingGlyphs[0], 'A') };
        var vertices = new List<TextVertex>();
        var stillMissing = new List<int>();

        TextLayout.LayOut(text, glyphs, vertices, stillMissing);
        TTF_DestroyText(text);

        Assert.Equal(6, vertices.Count);
        Assert.Equal([missingGlyphs[1]], stillMissing);
    }

    [Fact]
    public void CharactersThatTheFontDoesntHaveAreGlyphZero()
    {
        // The font has no Ā
        var text = CreateText("Ā");
        var glyphs = new List<int>();

        TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], glyphs);
        TTF_DestroyText(text);

        Assert.Equal([0], glyphs);
    }

    [Fact]
    public void AnEmptyStringLeavesNothingOfTheStringBefore()
    {
        // As GpuText keeps its bytes, which only grow: the old string is still in them, after the new one's length
        var text = CreateText(string.Empty);
        var bytes = "AB"u8.ToArray();
        TextLayout.SetString(text, bytes);
        var glyphs = new List<int>();

        TextLayout.SetString(text, bytes.AsSpan(0, 0));
        var size = TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], glyphs);
        TTF_DestroyText(text);

        Assert.Empty(glyphs);
        Assert.Equal(0, size.X);
    }

    // Where each glyph is on the baseline, in ems
    private Vector2[] LayOutPens(string value)
    {
        var text = CreateText(value);
        try
        {
            // Which glyphs SDL_ttf uses, in order: those of the characters, without the line ends
            var indices = new List<int>();
            TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], indices);
            var characters = value.Replace("\n", string.Empty, StringComparison.Ordinal);
            Assert.Equal(characters.Length, indices.Count);
            var glyphs = new Dictionary<int, GpuFontGlyph>();
            for (var i = 0; i < indices.Count; i++)
            {
                glyphs[indices[i]] = CreateGlyph(indices[i], characters[i]);
            }

            // Each glyph's rectangle starts where it is on the baseline
            var vertices = new List<TextVertex>();
            TextLayout.LayOut(text, glyphs, vertices, []);
            return [.. vertices.Where((_, i) => i % 6 == 0).Select(vertex => vertex.Position)];
        }
        finally
        {
            TTF_DestroyText(text);
        }
    }

    private GpuFontGlyph CreateGlyph(int index, char character)
    {
        var glyph = new FontFile.Glyph(index, character, new FontFile.Bounds(0, 0, 1, 1), new FontFile.Bounds(0, 0, 1, 1));
        Assert.True(GpuFontGlyph.TryCreate(_font, glyph, Vector2.One, out var atlasGlyph));
        return atlasGlyph;
    }

    private TTF_Text* CreateText(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        fixed (byte* pointer = bytes)
        {
            var text = TTF_CreateText(null, _font, pointer, (ulong)bytes.Length);
            Assert.True(text != null, CString.ToString(SDL_GetError()));
            return text;
        }
    }

    private float GetAdvance(char character)
    {
        int advance;
        Assert.True(TTF_GetGlyphMetrics(_font, character, null, null, null, null, &advance));
        return advance * OnePixel;
    }
}
