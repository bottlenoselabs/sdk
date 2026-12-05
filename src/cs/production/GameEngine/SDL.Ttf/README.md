# bottlenoselabs.SDL.Ttf

C# for [SDL_ttf 3](https://github.com/libsdl-org/SDL_ttf), which draws text with fonts such as `.ttf` and `.otf` files. It comes with the native library, and needs no other setup.

This package only has the bindings for now, in the static class `bottlenoselabs.SDL.Ttf.Interop`. They're 1:1 with SDL_ttf's C API, generated from its header, and use the types of [bottlenoselabs.SDL](https://www.nuget.org/packages/bottlenoselabs.SDL), such as `SDL_Surface`:

```csharp
using bottlenoselabs.SDL;
using static bottlenoselabs.SDL.Ttf.Interop;

if (!TryInitialize() || !TTF_Init())
{
    // The native library isn't next to the app, or SDL_ttf can't start
}

var font = TTF_OpenFont("Assets/Fonts/MyFont.ttf"u8, 24);
var surface = TTF_RenderText_Blended(font, "Hello"u8, 0, Rgba8U.White); // 0: until the end of the text
```

`TryInitialize` loads the native library, so call it before anything else.

| Platform | File |
| --- | --- |
| Windows x64, Arm64 | `runtimes/win-x64/native/SDL3_ttf.dll`, `runtimes/win-arm64/native/SDL3_ttf.dll` |
| macOS x64, Arm64 (macOS 15 or later) | `runtimes/osx-x64/native/libSDL3_ttf.dylib`, `runtimes/osx-arm64/native/libSDL3_ttf.dylib` |
| Linux x64, Arm64 (glibc 2.35 or later) | `runtimes/linux-x64/native/libSDL3_ttf.so`, `runtimes/linux-arm64/native/libSDL3_ttf.so` |

## Licenses

This repository's code is under the MIT license, in `LICENSE`. The native library has SDL_ttf (zlib), [FreeType](https://freetype.org) (the FreeType License), [HarfBuzz](https://github.com/harfbuzz/harfbuzz), [PlutoSVG](https://github.com/sammycage/plutosvg) and [PlutoVG](https://github.com/sammycage/plutovg) (all MIT, HarfBuzz an older form of it), with their texts in `licenses/`. FreeType asks to be named in your game's documentation. The texts do that, and `bottlenoselabs.Sdk.GameApp` puts them in the published game. Fonts have licenses of their own.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
