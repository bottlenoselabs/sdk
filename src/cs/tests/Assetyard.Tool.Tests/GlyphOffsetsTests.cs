// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;
using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine.Text;
using static bottlenoselabs.Assetyard.Tests.SubstitutionsFont;
using static bottlenoselabs.SDL.Interop;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.Assetyard.Tests;

public sealed unsafe class GlyphOffsetsTests : IDisposable
{
    private readonly bool _isInitialized;

    public GlyphOffsetsTests()
    {
        var libraryFileName = OperatingSystem.IsWindows() ? "SDL3_ttf.dll" : OperatingSystem.IsMacOS() ? "libSDL3_ttf.dylib" : "libSDL3_ttf.so";
        Assert.SkipUnless(
            File.Exists(Path.Combine(AppContext.BaseDirectory, libraryFileName)),
            "Needs the native SDL and SDL_ttf libraries: run ext/build-sdl.sh and ext/build-ttf.sh");
        Assert.True(TryInitialize());
        _isInitialized = TTF_Init();
        Assert.True(_isInitialized);
    }

    public void Dispose()
    {
        if (_isInitialized)
        {
            TTF_Quit();
        }
    }

    [Theory]
    [InlineData("Assets", "KenVectorFuture.ttf")]
    [InlineData("Fonts", TrueType)]
    [InlineData("Fonts", Cff)]
    public void TheOffsetsAreSdlTtfsWithoutHinting(string folder, string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, folder, fileName);
        var bytes = File.ReadAllBytes(path);
        var glyphsOfCharacters = CharacterMap.Read(bytes);
        var offsets = GlyphOffsets.Read(bytes, glyphsOfCharacters.Values.Distinct());
        var font = OpenFont(path);
        try
        {
            foreach (var (character, glyph) in glyphsOfCharacters)
            {
                int left;
                int top;
                Assert.True(TTF_GetGlyphMetrics(font, (uint)character, &left, null, null, &top, null));
                Assert.True(offsets.TryGetValue(glyph, out var offset), $"No offset for U+{character:X4}");
                Assert.True(new FontFile.BitmapOffset(left, top) == offset, $"U+{character:X4}: SDL_ttf's {(left, top)}, Assetyard's {offset}");
            }
        }
        finally
        {
            TTF_CloseFont(font);
        }
    }

    [Theory]
    [InlineData(TrueType)]
    [InlineData(Cff)]
    public void GlyphsWithoutACharacterHaveOffsetsToo(string fileName)
    {
        var offsets = GlyphOffsets.Read(Read(fileName), GlyphsWithoutCharacters);

        Assert.Equal(GlyphsWithoutCharacters, offsets.Keys.Order());
        Assert.Equal(new FontFile.BitmapOffset(61, 738), offsets[LigatureFI]);
    }

    [Fact]
    public void GlyphsThatArentInTheFontAreLeftOut()
    {
        var offsets = GlyphOffsets.Read(Read(TrueType), [LigatureFI, 1000]);

        Assert.Equal([LigatureFI], offsets.Keys);
        Assert.Empty(GlyphOffsets.Read(Read(Cff), [1000]));
        Assert.Empty(GlyphOffsets.Read("not a font"u8, [0]));
    }

    private static TTF_Font* OpenFont(string path)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(path);
        var font = TTF_OpenFont((CString)utf8, FontFile.LayoutSize);
        Marshal.FreeCoTaskMem(utf8);
        Assert.True(font != null, CString.ToString(SDL_GetError()));
        TTF_SetFontHinting(font, TTF_HintingFlags.TTF_HINTING_NONE);
        return font;
    }
}
