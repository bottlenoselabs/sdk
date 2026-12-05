# bottlenoselabs.SDL.Ttf

C# bindings for [SDL_ttf 3](https://github.com/libsdl-org/SDL_ttf), which renders and lays out text from TrueType and OpenType fonts, with kerning and writing such as Arabic. The static class `bottlenoselabs.SDL.Ttf.Interop` has SDL_ttf's C API, 1:1, generated from its header with [c2cs](https://github.com/bottlenoselabs/c2cs). It uses the types of [bottlenoselabs.SDL](https://www.nuget.org/packages/bottlenoselabs.SDL), such as `SDL_Surface` and `SDL_Color`. This package also has SDL_ttf's native library, and needs no other setup.

For text in games, drawn with the GPU and sharp at any size and angle, use [DNA Engine](https://www.nuget.org/packages/bottlenoselabs.DnaEngine) instead: it uses these bindings.

```csharp
using static bottlenoselabs.SDL.Interop;
using static bottlenoselabs.SDL.Ttf.Interop;

if (!TryInitialize() || !TTF_Init())
{
    // The native library isn't next to the app, or SDL_ttf can't start
}

var font = TTF_OpenFont("Assets/Fonts/MyFont.ttf"u8, 24);
var white = new SDL_Color { r = 255, g = 255, b = 255, a = 255 };
var surface = TTF_RenderText_Blended(font, "Hello"u8, 0, white); // 0: until the end of the text
```

`TryInitialize` loads the native library, so call it before anything else.

| Platform | File |
| --- | --- |
| Windows x64, Arm64 | `runtimes/win-x64/native/SDL3_ttf.dll`, `runtimes/win-arm64/native/SDL3_ttf.dll` |
| macOS x64, Arm64 (macOS 15 or later) | `runtimes/osx-x64/native/libSDL3_ttf.dylib`, `runtimes/osx-arm64/native/libSDL3_ttf.dylib` |
| Linux x64, Arm64 (glibc 2.35 or later) | `runtimes/linux-x64/native/libSDL3_ttf.so`, `runtimes/linux-arm64/native/libSDL3_ttf.so` |

## Licenses

This repository's code is under the MIT license, in `LICENSE`. The native library has SDL_ttf (zlib), [FreeType](https://freetype.org) (the FreeType License), [HarfBuzz](https://github.com/harfbuzz/harfbuzz), [PlutoSVG](https://github.com/sammycage/plutosvg) and [PlutoVG](https://github.com/sammycage/plutovg) (all MIT, HarfBuzz an older form of it), with their texts in `licenses/`. FreeType asks to be named in your app's documentation. The texts do that, and `bottlenoselabs.Sdk.GameApp` puts them in a published game. Fonts have licenses of their own.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
