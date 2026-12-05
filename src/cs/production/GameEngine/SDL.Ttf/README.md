# bottlenoselabs.SDL.Ttf

Text for games: drawn with the GPU API of [bottlenoselabs.SDL](https://www.nuget.org/packages/bottlenoselabs.SDL), sharp at any size and angle, on the screen or in a 3D world. [SDL_ttf 3](https://github.com/libsdl-org/SDL_ttf) lays it out, with kerning and writing such as Arabic. This package also has C# bindings for all of SDL_ttf, and its native library, and needs no other setup.

## Text with the GPU

Put a `.ttf` or `.otf` font in `Assets/Raw/`, and [Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) cooks it into a `.font` file: `Fonts/Title.ttf` becomes `Fonts/Title.font`. It has the characters of English and most languages of Western Europe; [Assetyard's readme](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/Assetyard/Assetyard.Tool/README.md#fonts) says how to add more. Then:

```csharp
using System.Numerics;
using bottlenoselabs.SDL;
using bottlenoselabs.SDL.Ttf;

// Once
device.TryLoadFont("Fonts/Title.font", out var font);
TextRenderer.TryCreate(device, window.Swapchain!.TextureFormat, out var textRenderer);
var score = font.CreateText("Score: 0");
score.Size = 32;                                          // Pixels per em, on the screen

// When it changes: it's laid out again only then
score.SetString($"Score: {points}");

// Each frame
textRenderer.Add(score, Matrix4x4.CreateTranslation(20, 20, 0), Rgba32F.White);
textRenderer.TryUpload(commandBuffer);                    // Before the render pass
// In the render pass
textRenderer.Draw(renderPass, TextRenderer.CreateScreenProjection(width, height));
```

- A text's coordinates start at the top left corner of its first line, with y down, in units of your choosing. `Size` is how many units an em is, and `Width` and `Height` are the text's size in those units. `WrapWidth` wraps lines at that width.
- The transform places a text. On the screen, the units are pixels. In a 3D world, give `TextRenderer.TryCreate` the depth texture's format, and draw with the camera's view and projection. Where y is up, flip the text first:

  ```csharp
  var transform = Matrix4x4.CreateScale(1, -1, 1) * Matrix4x4.CreateTranslation(position);
  textRenderer.Add(label, transform, Rgba32F.White);
  // In the render pass, with the depth texture
  textRenderer.Draw(renderPass, view * projection);
  ```

- Make each text once and keep it. Changing what it says with `SetString($"...")` makes no garbage, and neither does drawing, so texts don't make the garbage collector pause the game.
- With hot reload, a font changes when Assetyard cooks it again, and so do its texts.
- Dispose texts, fonts and the renderer before the device. Disposing a font disposes its texts.

### Outline and shadow

```csharp
var style = new TextStyle(Rgba32F.White)
{
    OutlineColor = Rgba32F.Black,
    OutlineWidth = 0.08f,                                 // In ems
    ShadowColor = new Rgba32F(0, 0, 0, 0.5f),
    ShadowOffset = new Vector2(0.06f, 0.06f),             // In ems, with y down
    ShadowSoftness = 0.1f                                 // In ems: 0 is a sharp edge
};
textRenderer.Add(score, transform, style);
```

The outline and the shadow's edge reach at most a sixth of an em out of the glyphs: that's how far the cooked font has distances.

### Glyphs that aren't cooked

Characters that the font doesn't have are drawn as its box for missing characters. Glyphs that it has but that aren't in the cooked atlas are left out, with a warning in the log: add their characters to the font's settings. That's also the case for glyphs that SDL_ttf puts in place of characters, such as ligatures like "fi", in fonts that have them.

## Bindings

The static class `bottlenoselabs.SDL.Ttf.Interop` has SDL_ttf's C API, 1:1, generated from its header. It uses the types of `bottlenoselabs.SDL`, such as `SDL_Surface`:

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

`TryInitialize` loads the native library, so call it before anything else. Text with the GPU calls it itself.

| Platform | File |
| --- | --- |
| Windows x64, Arm64 | `runtimes/win-x64/native/SDL3_ttf.dll`, `runtimes/win-arm64/native/SDL3_ttf.dll` |
| macOS x64, Arm64 (macOS 15 or later) | `runtimes/osx-x64/native/libSDL3_ttf.dylib`, `runtimes/osx-arm64/native/libSDL3_ttf.dylib` |
| Linux x64, Arm64 (glibc 2.35 or later) | `runtimes/linux-x64/native/libSDL3_ttf.so`, `runtimes/linux-arm64/native/libSDL3_ttf.so` |

## Licenses

This repository's code is under the MIT license, in `LICENSE`. The native library has SDL_ttf (zlib), [FreeType](https://freetype.org) (the FreeType License), [HarfBuzz](https://github.com/harfbuzz/harfbuzz), [PlutoSVG](https://github.com/sammycage/plutosvg) and [PlutoVG](https://github.com/sammycage/plutovg) (all MIT, HarfBuzz an older form of it), with their texts in `licenses/`. FreeType asks to be named in your game's documentation. The texts do that, and `bottlenoselabs.Sdk.GameApp` puts them in the published game. Fonts have licenses of their own.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
