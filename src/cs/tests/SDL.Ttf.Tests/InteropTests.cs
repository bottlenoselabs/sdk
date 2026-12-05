// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Reflection;
using System.Runtime.InteropServices;
using bottlenoselabs.Bindings.Runtime;
using static bottlenoselabs.SDL.Interop;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.SDL.Ttf.Tests;

public sealed unsafe class InteropTests : IDisposable
{
    private readonly bool _isInitialized;
    private readonly TTF_Font* _font;

    public InteropTests()
    {
        // Skipped without the library, but a library that doesn't load is a failure
        var libraryFileName = OperatingSystem.IsWindows() ? "SDL3_ttf.dll" : OperatingSystem.IsMacOS() ? "libSDL3_ttf.dylib" : "libSDL3_ttf.so";
        Assert.SkipUnless(
            File.Exists(Path.Combine(AppContext.BaseDirectory, libraryFileName)),
            "Needs the native SDL and SDL_ttf libraries: run ext/build-sdl.sh and ext/build-ttf.sh");
        Assert.True(TryInitialize(), $"{libraryFileName} is there, but doesn't load");

        _isInitialized = TTF_Init();
        Assert.True(_isInitialized);

        var path = Marshal.StringToCoTaskMemUTF8(Path.Combine(AppContext.BaseDirectory, "Assets", "KenVectorFuture.ttf"));
        _font = TTF_OpenFont((CString)path, 16);
        Marshal.FreeCoTaskMem(path);
        Assert.True(_font != null, CString.ToString(SDL_GetError()));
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
    public void TheLibraryHasTheVersionOfTheBindings()
    {
        Assert.Equal(SDL_TTF_VERSION, TTF_Version());
    }

    [Fact]
    public void EveryFunctionIsInTheNativeLibrary()
    {
        var library = NativeLibrary.Load("SDL3_ttf", typeof(InteropTests).Assembly, DllImportSearchPath.AssemblyDirectory);
        var names = typeof(Interop).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(static method => method.Name.StartsWith("TTF_", StringComparison.Ordinal))
            .Select(static method => method.Name)
            .ToArray();

        Assert.True(names.Length > 100);
        Assert.DoesNotContain(names, name => !NativeLibrary.TryGetExport(library, name, out _));
    }

    [Fact]
    public void LongerTextIsWider()
    {
        var shortSize = MeasureText("Hi"u8);
        var longSize = MeasureText("Hi there"u8);

        Assert.True(shortSize.Width > 0);
        Assert.True(longSize.Width > shortSize.Width);
        Assert.Equal(TTF_GetFontHeight(_font), longSize.Height);
    }

    [Fact]
    public void TextIsDrawnInItsColor()
    {
        var color = new SDL_Color { r = 255, a = 255 };
        var surface = TTF_RenderText_Blended(_font, "Hello"u8, 0, color);
        Assert.True(surface != null, CString.ToString(SDL_GetError()));

        var solidPixels = 0;
        var otherPixels = 0;
        for (var y = 0; y < surface->h; y++)
        {
            for (var x = 0; x < surface->w; x++)
            {
                byte red, green, blue, alpha;
                Assert.True(SDL_ReadSurfacePixel(surface, x, y, &red, &green, &blue, &alpha));
                solidPixels += alpha == 255 ? 1 : 0;
                otherPixels += alpha != 0 && (red, green, blue) != (255, 0, 0) ? 1 : 0;
            }
        }

        SDL_DestroySurface(surface);

        Assert.True(solidPixels > 0);
        Assert.Equal(0, otherPixels);
    }

    [Fact]
    public void TextCanGoFromRightToLeft()
    {
        // Only with HarfBuzz, which writing such as Arabic needs
        Assert.True(TTF_SetFontDirection(_font, TTF_Direction.TTF_DIRECTION_RTL), CString.ToString(SDL_GetError()));
        Assert.Equal(TTF_Direction.TTF_DIRECTION_RTL, TTF_GetFontDirection(_font));
    }

    private (int Width, int Height) MeasureText(ReadOnlySpan<byte> text)
    {
        int width, height;
        Assert.True(TTF_GetStringSize(_font, text, 0, &width, &height), CString.ToString(SDL_GetError()));
        return (width, height);
    }
}
