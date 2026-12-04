# SDL examples

SDL's official examples in C#, with this repository's engine, and [a few more](#more). Each is in one file, in a folder for its category. They don't need a GPU, and nothing has to be cooked. For SDL's GPU API, see the [GPU examples](../Gpu/README.md).

Run these in the repository's root folder:

```bash
ext/build-sdl.sh                                                        # Once: the native SDL library, in lib/
dotnet run --project src/cs/examples/SdlExamples
```

Keys 1 and 2, or page up and page down, go to the previous and the next example, and Escape quits. To start with one, add its name: `dotnet run --project src/cs/examples/SdlExamples -- Primitives`.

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

## Audio

Playing sound. The first four have nothing to see.

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`SimplePlayback`](Audio/01_SimplePlayback.cs) | Making a tone, a bit more of it in each frame |
| 2 | [`SimplePlaybackCallback`](Audio/02_SimplePlaybackCallback.cs) | Making the same tone at the moment that it's needed |
| 3 | [`LoadWav`](Audio/03_LoadWav.cs) | Playing a WAV file |
| 4 | [`MultipleStreams`](Audio/04_MultipleStreams.cs) | Playing two sounds at once |
| 5 | [`PlanarData`](Audio/05_PlanarData.cs) | Sound for only the left or the right speaker, and buttons for the mouse |

`LoadWav` and `MultipleStreams` need SDL's source, in `ext/SDL`, for their sounds. If you've built the native library, you have it.

## Camera

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`ReadAndDraw`](Cameras/01_ReadAndDraw.cs) | Showing what the first camera sees. The system can ask first whether that's fine |

## Pen

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`DrawingLines`](Pen/01_DrawingLines.cs) | Drawing with a pen, whose pressure counts, into a texture |

## Asyncio

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`LoadBitmaps`](AsyncIO/01_LoadBitmaps.cs) | Loading images in the background |

## Misc

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`Power`](Misc/01_Power.cs) | The battery |
| 2 | [`CopyAndPaste`](Misc/02_CopyAndPaste.cs) | Text in the clipboard, and buttons for the mouse |

## Demo

Small games and programs.

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`Snake`](Demo/01_Snake.cs) | The game Snake, with the arrow keys or the hat of a joystick. R starts again, and Q quits |
| 2 | [`Woodeneye008`](Demo/02_Woodeneye008.cs) | A shooter for up to four players on one screen, each with a mouse and a keyboard. W, A, S and D walk, the space bar jumps, and any button of the mouse shoots |
| 3 | [`InfiniteMonkeys`](Demo/03_InfiniteMonkeys.cs) | Monkeys that hit random keys until they've typed a poem |
| 4 | [`BytePusher`](Demo/04_BytePusher.cs) | A computer that can only copy bytes, with a picture, sound and 16 keys |

In `Woodeneye008`, players join when they move their mouse or press a key. On some systems, such as macOS, all mice and keyboards are one, so there's only one player.

`InfiniteMonkeys` can have another number of monkeys and another text: `-- InfiniteMonkeys --monkeys 1000 text.txt`.

`BytePusher` needs a program. Drop one on the window, or add its path: `-- BytePusher program.BytePusher`. The [page about BytePusher](https://esolangs.org/wiki/BytePusher) has some. Programs use keys 1 and 2 themselves, so only page up and page down go to the other examples there.

## More

These aren't from SDL. They're for things that many 2D games need, and SDL has no example for.

| Number | Example | What it shows |
| --- | --- | --- |
| 1 | [`ColorKeying`](More/01_ColorKeying.cs) | Making one color of an image transparent |
| 2 | [`SpriteSheets`](More/02_SpriteSheets.cs) | An animation whose pictures are all in one image |
| 3 | [`Flipping`](More/03_Flipping.cs) | Drawing an image flipped, and rotated too |
| 4 | [`Blending`](More/04_Blending.cs) | All ways to mix an image with what's behind it |
| 5 | [`MouseInput`](More/05_MouseInput.cs) | Dragging, double clicks and the wheel |
| 6 | [`KeyInput`](More/06_KeyInput.cs) | Walking while a key is held, and jumping when one is pressed |

`Robot.cs` has the robot that several of them show.

The other numbers are those of SDL's examples, which have gaps.

`Game.cs` has the window and the list of examples. `EventMessages.cs` is for `JoystickEvents` and `GamepadEvents`. An example that doesn't work on a computer, such as `ReadAndDraw` without a camera, says so in the window, or ends the program if you started with it.

## Where they're from

The examples under [More](#more), `robot.png` and `light.png` were made for this repository, and have its license.

The others are changed versions of [SDL's examples](https://github.com/libsdl-org/SDL/tree/main/examples), which are in C and in the public domain. The other images are from SDL's tests, unchanged. So are the WAV files, which aren't in this repository, but copied from SDL's when it builds:

- `sample.wav` is from the song [The Living Proof](https://itunes.apple.com/us/album/the-living-proof/id4153978), copyright 1996 Will Provost, who lets SDL distribute it.
- `sword.wav` is [sword04.wav](https://freesound.org/s/27858/) by Erdie, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

`left.raw` and `right.raw` are in the code of SDL's example.

This is SDL's license:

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
