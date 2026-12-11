// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using bottlenoselabs.Bindings.Runtime;
using static bottlenoselabs.SDL.Interop;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text.Tests;

public sealed unsafe class TextLayoutTests : IDisposable
{
    private const float OnePixel = 1 / TextLayout.Size;
    private const int CharacterOfBox = 0x10FFFF;
    private const int LigatureFI = 12;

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
    [InlineData("ÏA")]
    [InlineData("£Ð")]
    public void TextsStartWhereTheirInkDoes(string value)
    {
        var pens = LayOutPens(value);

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
    public void GlyphsThatArentInTheAtlasAreTheBoxForMissingCharactersInTheMiddleOfTheirPlace()
    {
        var text = CreateText("A€");
        var missingGlyphs = new List<MissingGlyph>();
        TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], missingGlyphs);
        var a = CreateGlyph(missingGlyphs[0].Index, 'A');
        var euro = CreateGlyph(missingGlyphs[1].Index, '€');
        var box = CreateGlyph(0, CharacterOfBox).Glyph;
        var cookedVertices = new List<TextVertex>();
        TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph> { [0] = box, [a.Index] = a.Glyph, [euro.Index] = euro.Glyph }, cookedVertices, []);
        var vertices = new List<TextVertex>();
        var stillMissing = new List<MissingGlyph>();

        TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph> { [0] = box, [a.Index] = a.Glyph }, vertices, stillMissing);
        TTF_DestroyText(text);

        Assert.Equal([new MissingGlyph(euro.Index, new Rune('€'))], stillMissing);
        Assert.Equal(12, vertices.Count);
        var euroPenPosition = cookedVertices[6].Position;
        var middleOfEuro = euroPenPosition.X + (GetAdvance('€') / 2);
        var boxTopLeft = vertices[6].Position;
        var boxBottomRight = vertices[10].Position;
        Assert.Equal(middleOfEuro, (boxTopLeft.X + boxBottomRight.X) / 2, OnePixel);
        Assert.Equal(euroPenPosition.Y, boxTopLeft.Y, OnePixel);
    }

    [Fact]
    public void GlyphsThatArentInTheAtlasAreLeftOutWithoutABox()
    {
        var text = CreateText("A€");
        var missingGlyphs = new List<MissingGlyph>();
        TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], missingGlyphs);
        var a = CreateGlyph(missingGlyphs[0].Index, 'A');
        var vertices = new List<TextVertex>();

        TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph> { [a.Index] = a.Glyph }, vertices, []);
        TTF_DestroyText(text);

        Assert.Equal(6, vertices.Count);
    }

    [Fact]
    public void MissingGlyphsSayWhichCharacterTheyAreFor()
    {
        var text = CreateText("Ü\n€ŮA");
        var missingGlyphs = new List<MissingGlyph>();

        TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], missingGlyphs);
        TTF_DestroyText(text);

        Assert.Equal(["Ü", "€", "Ů", "A"], missingGlyphs.Select(glyph => glyph.Character.ToString()));
    }

    [Fact]
    public void MissingGlyphsSayWhichCharacterTheyAreForOnLinesThatWrap()
    {
        var text = CreateText("AB €Ů");
        Assert.True(TTF_SetTextWrapWidth(text, (int)(GetAdvance('A') * 3 / OnePixel)));
        var missingGlyphs = new List<MissingGlyph>();

        TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], missingGlyphs);
        var lineCount = text->num_lines;
        TTF_DestroyText(text);

        Assert.Equal(2, lineCount);
        Assert.Equal(["A", "B", "€", "Ů"], missingGlyphs.Select(glyph => glyph.Character.ToString()));
    }

    [Fact]
    public void CharactersThatTheFontDoesntHaveAreGlyphZero()
    {
        var text = CreateText("Ā");
        var glyphs = new List<MissingGlyph>();

        TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], glyphs);
        TTF_DestroyText(text);

        Assert.Equal([new MissingGlyph(0, new Rune('Ā'))], glyphs);
    }

    [Fact]
    public void AnEmptyStringLeavesNothingOfTheStringBefore()
    {
        var text = CreateText(string.Empty);
        var bytes = "AB"u8.ToArray();
        TextLayout.SetString(text, bytes);
        var glyphs = new List<MissingGlyph>();

        TextLayout.SetString(text, bytes.AsSpan(0, 0));
        var size = TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], glyphs);
        TTF_DestroyText(text);

        Assert.Empty(glyphs);
        Assert.Equal(0, size.X);
    }

    private Vector2[] LayOutPens(string value)
    {
        var text = CreateText(value);
        try
        {
            var missingGlyphs = new List<MissingGlyph>();
            TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], missingGlyphs);
            var characters = value.Replace("\n", string.Empty, StringComparison.Ordinal);
            Assert.Equal(characters.Length, missingGlyphs.Count);
            var glyphs = new Dictionary<int, GpuFontGlyph>();
            foreach (var missingGlyph in missingGlyphs)
            {
                glyphs[missingGlyph.Index] = CreateGlyph(missingGlyph.Index, missingGlyph.Character.Value).Glyph;
            }

            var vertices = new List<TextVertex>();
            TextLayout.LayOut(text, glyphs, vertices, []);
            return [.. vertices.Where((_, i) => i % 6 == 0).Select(vertex => vertex.Position)];
        }
        finally
        {
            TTF_DestroyText(text);
        }
    }

    [Fact]
    public void AGlyphWithoutACharacterIsWhereSdlTtfPutsIt()
    {
        var path = Marshal.StringToCoTaskMemUTF8(Path.Combine(AppContext.BaseDirectory, "Assets", "Substitutions.ttf"));
        var font = TTF_OpenFont((CString)path, TextLayout.Size);
        Marshal.FreeCoTaskMem(path);
        Assert.True(font != null, CString.ToString(SDL_GetError()));
        TextLayout.SetUp(font);
        var text = CreateText(font, "fi");
        try
        {
            var missingGlyphs = new List<MissingGlyph>();
            TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph>(), [], missingGlyphs);
            var ligature = Assert.Single(missingGlyphs);
            Assert.Equal(new MissingGlyph(LigatureFI, new Rune('f')), ligature);
            var glyph = new FontFile.Glyph(LigatureFI, FontFile.NoCharacter, new FontFile.BitmapOffset(61, 738), default, new FontFile.Bounds(0, 0, 1, 1));
            Assert.True(GpuFontGlyph.TryCreate(font, glyph, Vector2.One, out var atlasGlyph));
            var vertices = new List<TextVertex>();

            TextLayout.LayOut(text, new Dictionary<int, GpuFontGlyph> { [LigatureFI] = atlasGlyph }, vertices, []);

            Assert.Equal(new Vector2(61, -738), atlasGlyph.PenToBitmap);
            Assert.Equal(new Vector2(0, TTF_GetFontAscent(font) * OnePixel), vertices[0].Position);
        }
        finally
        {
            TTF_DestroyText(text);
            TTF_CloseFont(font);
        }
    }

    private (int Index, GpuFontGlyph Glyph) CreateGlyph(int index, int character)
    {
        var glyph = new FontFile.Glyph(index, character, default, new FontFile.Bounds(0, 0, 1, 1), new FontFile.Bounds(0, 0, 1, 1));
        Assert.True(GpuFontGlyph.TryCreate(_font, glyph, Vector2.One, out var atlasGlyph));
        return (index, atlasGlyph);
    }

    private TTF_Text* CreateText(string value)
    {
        return CreateText(_font, value);
    }

    private static TTF_Text* CreateText(TTF_Font* font, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        fixed (byte* pointer = bytes)
        {
            var text = TTF_CreateText(null, font, pointer, (ulong)bytes.Length);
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
