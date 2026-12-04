# SDL examples

SDL's official examples in C#, with this repository's engine. Each is in one file, in a folder for its category. They don't need a GPU, and nothing has to be cooked. For SDL's GPU API, see the [GPU examples](../Gpu/README.md).

Run these in the repository's root folder:

```bash
ext/build-sdl.sh                                                        # Once: the native SDL library, in lib/
dotnet run --project src/cs/examples/SdlExamples
```

Keys 1 and 2 go to the previous and the next example, and Escape quits. To start with one, add its name: `dotnet run --project src/cs/examples/SdlExamples -- Primitives`.

## Renderer

Drawing in 2D, with `Renderer2D`.

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`Clear`](Renderer/01_Clear.cs) | Filling the window with a color |
| 2 | [`Primitives`](Renderer/02_Primitives.cs) | Points, lines and rectangles, over each other |
| 3 | [`Lines`](Renderer/03_Lines.cs) | Single lines, and lines that are connected |
| 4 | [`Points`](Renderer/04_Points.cs) | Moving many points, and drawing them all at once |
| 5 | [`Rectangles`](Renderer/05_Rectangles.cs) | Rectangles, filled or only their sides, one or several at a time |
| 6 | [`Textures`](Renderer/06_Textures.cs) | Drawing an image, more than once |
| 7 | [`StreamingTextures`](Renderer/07_StreamingTextures.cs) | Changing the pixels of a texture in each frame |
| 8 | [`RotatingTextures`](Renderer/08_RotatingTextures.cs) | Rotating an image |
| 9 | [`ScalingTextures`](Renderer/09_ScalingTextures.cs) | Drawing an image larger and smaller |
| 10 | [`Geometry`](Renderer/10_Geometry.cs) | Triangles with colors and parts of an image |
| 11 | [`ColorMods`](Renderer/11_ColorMods.cs) | Changing the colors of an image |
| 14 | [`Viewport`](Renderer/14_Viewport.cs) | Drawing into a part of the window |
| 15 | [`ClipRectangle`](Renderer/15_ClipRectangle.cs) | Showing only what's in a rectangle |
| 17 | [`ReadPixels`](Renderer/17_ReadPixels.cs) | Getting back what was drawn, and changing it |
| 18 | [`DebugText`](Renderer/18_DebugText.cs) | Text with SDL's small font for debugging |
| 19 | [`AffineTextures`](Renderer/19_AffineTextures.cs) | A cube that rotates, with an image on each side |

## Input

Joysticks and gamepads. They can be connected at any time, also after the start. A gamepad is a joystick whose buttons are known.

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`JoystickPolling`](Input/01_JoystickPolling.cs) | Asking for what's pressed on a joystick |
| 2 | [`JoystickEvents`](Input/02_JoystickEvents.cs) | Being told what happens on joysticks |
| 3 | [`GamepadPolling`](Input/03_GamepadPolling.cs) | Asking for what's pressed on a gamepad |
| 4 | [`GamepadEvents`](Input/04_GamepadEvents.cs) | Being told what happens on gamepads |

## Pen

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`DrawingLines`](Pen/01_DrawingLines.cs) | Drawing with a pen, whose pressure counts, into a texture |

## Misc

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`Power`](Misc/01_Power.cs) | The battery |
| 2 | [`CopyAndPaste`](Misc/02_CopyAndPaste.cs) | Text in the clipboard, and buttons for the mouse |

The numbers are those of SDL's examples, which have gaps.

`Game.cs` has the window and the list of examples. `EventMessages.cs` is for `JoystickEvents` and `GamepadEvents`.

## Where they're from

These are changed versions of [SDL's examples](https://github.com/libsdl-org/SDL/tree/main/examples), which are in C and in the public domain. The images are from SDL's tests, unchanged. This is SDL's license:

```text
Copyright (C) 1997-2026 Sam Lantinga <slouken@libsdl.org>
  
This software is provided 'as-is', without any express or implied
warranty.  In no event will the authors be held liable for any damages
arising from the use of this software.

Permission is granted to anyone to use this software for any purpose,
including commercial applications, and to alter it and redistribute it
freely, subject to the following restrictions:
  
1. The origin of this software must not be misrepresented; you must not
   claim that you wrote the original software. If you use this software
   in a product, an acknowledgment in the product documentation would be
   appreciated but is not required. 
2. Altered source versions must be plainly marked as such, and must not be
   misrepresented as being the original software.
3. This notice may not be removed or altered from any source distribution.
```
