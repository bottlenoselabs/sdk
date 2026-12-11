# DnaEngine.UI

Menus, HUDs and other user interfaces for games, drawn with DNA Engine's GPU API, in the `bottlenoselabs.DnaEngine.UI` namespace. It's in the [bottlenoselabs.DnaEngine](https://www.nuget.org/packages/bottlenoselabs.DnaEngine) package, which games that use `bottlenoselabs.Sdk.GameApp` already have. A panel can be on the screen, or anywhere in a 3D world, such as a hologram in front of the player, and is sharp at any size and angle. Text is drawn with the engine's [text](../DnaEngine.Text/README.md). For tools that only you see while you make the game, use ImGui instead.

It does each of the four types of game UI that Erik Fagerholt and Magnus Lorentzon named in "Beyond the HUD" (2009). They differ in whether the player's character knows of the UI, and whether it's in the world or on the screen:

| Type | What it is | Placement |
| --- | --- | --- |
| Diegetic | In the world, and the character knows of it, such as a terminal's screen, a car's dashboard, or Dead Space's inventory, a hologram that the character's suit shows | `UIPlacement.OnObject` or `InWorld` |
| Non-diegetic | On the screen, only for the player, such as health, ammo and menus | `UIPlacement.OnScreen` |
| Spatial | In the world, only for the player, such as a waypoint, a name over a character, or a ring on the floor | `UIPlacement.TryOverWorldPosition`, `FacingCamera` or `InWorld` |
| Meta | On the screen, and the character feels it, such as the screen's edges going red when they're hurt, or a cracked visor | `UIPlacement.OnScreen`, over the whole screen, with a style's `InnerGlow` |

Most games mix them, and each can go wrong. Diegetic UI can be hard to read, or slow when it matters, so offer a classic HUD too. A HUD that shows everything all the time is clutter: show what changed, and hide it after a while, with a panel's `opacity`. Too many markers in the world are noise: fade them out when they're no longer needed. Screen effects hide what's on the screen when the player most needs to see it, and can make some sick, so let players turn them off.

## Use

The user interface is described again each frame, from what the game is now, in panels. A panel has what's in it in a column, which can have rows, columns, grids and boxes, with texts, images, progress bars and buttons in them.

```csharp
using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Text;
using bottlenoselabs.DnaEngine.UI;

// Once, with the depth texture's format if the render pass has one
if (!device.LoadFont("Fonts/Title.font").TryGetValue(out var font) ||
    !GameUI.Create(device, window, font, device.SupportedDepthStencilTargetFormat).TryGetValue(out var ui))
{
    return;
}

// For every event, in Application.OnEvent
ui.HandleEvent(e);

// Each frame
ui.BeginFrame(deltaTime);
var screenSize = new Vector2(window.SizeInPixels.Width, window.SizeInPixels.Height);
ui.BeginPanel(1, UIPlacement.OnScreen(new Vector2(20, 20), screenSize), new Vector2(320, 160));
ui.Text($"Health: {health}");
ui.ProgressBar(health / 100f, new Vector2(280, 16));
if (ui.Button("Quit"))
{
    Exit();
}

ui.EndPanel();
_ = ui.Upload(commandBuffer);                             // Before the render pass
// In the render pass, after the world
ui.Draw(renderPass);
```

- Sizes are in a panel's units. On the screen they're pixels, times the `scale` given to `OnScreen`; in the world, `unitsPerMeter` says how many make a meter. y goes down from the panel's top left corner.
- A panel on an [entity](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#entities), such as a terminal's screen, is placed with `OnObject` and the matrix of the entity's `WorldTransform3D`, so it goes where the entity goes.
- Panels that are depth tested are drawn first, hidden behind what's closer in the world, and then the others in the order they were begun. Panels in the world are depth tested unless their placement says otherwise, such as a waypoint seen through walls.
- A panel's `opacity`, from 0 to 1, fades it and all that's in it, such as a HUD that hides when nothing changes.
- A placement that `IsMouseTransparent` lets the mouse through to the panels behind it, such as a marker in front of a terminal, or a screen effect over everything.
- Describing panels makes no garbage once the texts it needs are made, so it doesn't make the garbage collector pause the game. Texts with values, such as `$"Health: {health}"`, don't make strings.

## Layout

| Call | What it does |
| --- | --- |
| `BeginColumn` / `EndColumn` | What's in it is under each other. Its alignment puts it at the left, in the middle or at the right |
| `BeginRow` / `EndRow` | What's in it is next to each other. Its alignment puts it at the top, in the middle or at the bottom |
| `BeginGrid` / `EndGrid` | Cells of the same size, from left to right, then down, with what's in each in its middle |
| `BeginBox` / `EndBox` | A box with a style, with what's in it in its middle, or at its top |
| `PlaceNextAt` | Puts what's next at a position, such as the skills of a tree, without moving what's after it |
| `Space` | Leaves a space |

## What's in panels

| Call | What it adds |
| --- | --- |
| `Text` | A text, in the style's size and color, or others. A `GpuText` that the game keeps from frame to frame, such as one that wraps, whose height it needs first, is drawn in its own size |
| `Image` | A texture, such as an icon, tinted by a color: white icons can be any color |
| `Box` | A box with nothing in it: a line, or a circle or a ring, with a corner radius of half its size |
| `ProgressBar` | A bar, such as of health |
| `Line` | A line between two points, such as between the skills of a tree |
| `Button`, or `BeginButton` / `EndButton` | A button with a text, or with anything in it. It returns whether it was pressed. It can be selected, such as the tab that's open, and `EndButton(out var isFocused)` says whether it has the focus, such as to show what it's for. `BeginButton`'s alignment puts what's in it at the left, such as for the lines of a list |

## Input

Buttons are pressed with the mouse, even on a panel in the world, where the mouse is a ray from the camera. In the window's [relative mouse mode](https://wiki.libsdl.org/SDL3/SDL_SetWindowRelativeMouseMode), such as in a first-person game whose mouse looks around, the mouse points at the middle of the screen, and what's there has the focus. The arrow keys, a gamepad's D-pad and its left stick move the focus to the closest button in that direction, in the same panel, and Enter, Space or the gamepad's south button press it. `IsCancelPressed` says that Escape, Backspace or the gamepad's east button was pressed, such as to close a menu. `Focus` gives a button the focus, such as the first one of a menu that opens, and `IsMouseOverPanel` says whether a click is for the user interface rather than the game.

## Style

`UIStyle` has the text's size and color, the spacing and padding, and how panels, boxes, buttons and progress bars look. A `UIBoxStyle` has a fill, a border, corners that are rounded or cut off at 45 degrees, a glow outside, and an inner glow, such as a red one at the edges of a panel over the whole screen when the player is hurt. Make a style once for each look, such as one for the HUD and one for a hologram, and set `ui.Style` before the panels that have it:

```csharp
var hologram = new UIStyle
{
    TextColor = new Rgba32F(0.45f, 0.9f, 1, 1),
    Panel = new UIBoxStyle(new Rgba32F(0.02f, 0.09f, 0.12f, 0.8f))
    {
        BorderColor = new Rgba32F(0.45f, 0.9f, 1, 0.8f), BorderWidth = 2, CornerCut = 32, Glow = 18
    }
};
```

## The developer menu

`DeveloperMenu` is a menu over the game for whoever makes it or play tests it, with the game's [commands](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#commands-and-the-developer-menu) on pages, and a console with what the game logged. It's made with `GameUI`, on the screen, and builds for players leave it out. See [the developer menu](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#the-developer-menu).

## Example

[Outpost](https://github.com/bottlenoselabs/sdk/tree/main/src/cs/games/Outpost) is a room with each type: a terminal's screen and an inventory as a hologram, a HUD that hides when nothing changes and a pause menu, markers, and red at the screen's edges when the player is hurt. Its pause menu turns the screen effects off, or the HUD to a classic one, and the key under Escape opens its developer menu. The room, the player and the reactor are entities, and the user interface is placed from where they are.
