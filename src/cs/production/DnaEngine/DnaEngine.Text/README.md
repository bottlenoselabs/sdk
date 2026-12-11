# DnaEngine.Text

Text for games: drawn with DNA Engine's GPU API, sharp at any size and angle, on the screen or in a 3D world, in the `bottlenoselabs.DnaEngine.Text` namespace. [SDL_ttf 3](https://github.com/libsdl-org/SDL_ttf) lays it out, with kerning and writing such as Arabic, through its bindings in [bottlenoselabs.SDL.Ttf](https://www.nuget.org/packages/bottlenoselabs.SDL.Ttf). It's in the [bottlenoselabs.DnaEngine](https://www.nuget.org/packages/bottlenoselabs.DnaEngine) package, which games that use `bottlenoselabs.Sdk.GameApp` already have, and needs no other setup.

## Text with the GPU

Put a `.ttf` or `.otf` font in `Assets/Raw/`, and [Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) cooks it into a `.font` file: `Fonts/Title.ttf` becomes `Fonts/Title.font`. It has the characters of English and most languages of Western Europe; [Assetyard's readme](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/Assetyard/Assetyard.Tool/README.md#fonts) says how to add more. Then:

```csharp
using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Text;

// Once
if (!device.LoadFont("Fonts/Title.font").TryGetValue(out var font) ||
    !TextRenderer.Create(device, window.Swapchain!.TextureFormat).TryGetValue(out var textRenderer) ||
    !font.CreateText("Score: 0").TryGetValue(out var score))
{
    return;
}

score.Size = 32;                                          // Pixels per em, on the screen

// When it changes: it's laid out again only then
score.SetString($"Score: {points}");

// Each frame
textRenderer.Add(score, Matrix4x4.CreateTranslation(20, 20, 0), Rgba32F.White);
_ = textRenderer.Upload(commandBuffer);                   // Before the render pass
// In the render pass
textRenderer.Draw(renderPass, TextRenderer.CreateScreenProjection(width, height));
```

- A text's coordinates start at the top left corner of its first line, with y down, in units of your choosing. `Size` is how many units an em is, and `Width` and `Height` are the text's size in those units. `WrapWidth` wraps lines at that width.
- The transform places a text. On the screen, the units are pixels. In a 3D world, give `TextRenderer.Create` the depth texture's format, and draw with the camera's view and projection. Where y is up, flip the text first:

  ```csharp
  var transform = Matrix4x4.CreateScale(1, -1, 1) * Matrix4x4.CreateTranslation(position);
  textRenderer.Add(label, transform, Rgba32F.White);
  // In the render pass, with the depth texture
  textRenderer.Draw(renderPass, view * projection);
  ```

- Make each text once and keep it. Changing what it says with `SetString($"...")` makes no garbage, and neither does drawing, so texts don't make the garbage collector pause the game.
- With hot reload, a font changes when Assetyard cooks it again, and so do its texts and its measures.
- Dispose texts, fonts and the renderer before the device. Disposing a font disposes its texts.

### Lining texts up

A font has its measures in ems, as texts are laid out: times a text's `Size`, they're in the text's units.

| Measure | What it is |
| --- | --- |
| `Ascent` | From the top of a line to its baseline |
| `Descent` | From the baseline to the bottom of a line |
| `LineHeight` | From the top of a line to the top of the next |
| `CapHeight` | How high capitals are on the baseline, such as H |
| `XHeight` | How high lowercase letters are on the baseline, such as x |

A text has `LineCount` lines, and `GetBaseline(line)` is how far each line's baseline is from the text's top, in its units. That's usually `Ascent` times `Size` for the first line, and a `LineHeight` more for each line after it. SDL_ttf moves a line down, though, by as much as its glyphs rise above the font's ascent, such as accents on capitals in some fonts. An empty text has one line, and a line break at the end starts another.

```csharp
// A count in the corner of a slot: its capitals' tops level with the slot's top
var capitalsTop = count.GetBaseline(0) - (font.CapHeight * count.Size);
textRenderer.Add(count, Matrix4x4.CreateTranslation(slotRight - count.Width, slotTop - capitalsTop, 0), Rgba32F.White);
```

- `CapHeight` and `XHeight` are the ones the font gives. For a font that doesn't, they're how high its H and its x are, and 0 for a font that has neither.
- Baselines are where SDL_ttf puts them at 1,024 pixels per em, as it lays texts out at that size: it rounds the ascent up to a whole pixel there. A text drawn at another size is scaled from that layout, so its baselines aren't rounded to whole pixels at that size, as SDL_ttf's are when it draws a text at the size itself.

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

### Characters that a font can't draw

A font draws the glyphs that Assetyard cooked. In place of anything else, a text has the font's box for missing characters, so nothing goes missing without a sign:

- **A character that the font doesn't have.**
- **A glyph that the font has but that wasn't cooked.** The log names its character, once: add it to the font's settings. A font can also put glyphs in place of characters, such as a ligature like "fi" in fonts that have one: Assetyard cooks those when it cooks all their characters. Where one wasn't cooked, the log says which character the text has there, and to add the characters after it.

Players type names and chat, and servers send texts, so a game can't know all the characters its texts will have. `CanDraw` says whether the font can draw a character, or each character of a string, without making garbage. Line breaks count as drawn:

```csharp
if (!font.CanDraw(playerName))
{
    // Keep what it can't draw out of a text field, or put something else in its place
}

var canDrawEuro = font.CanDraw(new Rune('€'));
```

It checks characters, not the glyphs that a font puts in their place, such as ligatures.

## Licenses

SDL_ttf, and FreeType and HarfBuzz in it, come from the [bottlenoselabs.SDL.Ttf](https://www.nuget.org/packages/bottlenoselabs.SDL.Ttf) package, with their licenses. FreeType asks to be named in your game's documentation: `bottlenoselabs.Sdk.GameApp` puts the texts in the published game. Fonts have licenses of their own.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
