# Game tools

Tools shown over your game while it runs, for making it: an editor for its assets and models, and your own with [Dear ImGui](https://github.com/ocornut/imgui). They're in the `bottlenoselabs.DnaEngine` and `bottlenoselabs.DnaEngine.Editor` packages, which every game has.

They need a game that draws with the engine's GPU API, not with a window's `Renderer`.

## The editor

`bottlenoselabs.DnaEngine.Editor` has two tools so far:

- **Assets:** which are cooking, the errors of those that can't be cooked, and a button to cook one again.
- **Models:** any of the game's cooked models, to turn with the mouse and zoom with its wheel, with its animations and shape keys. It has its own copy of the model and its own shaders, so it doesn't change the game.

```csharp
using bottlenoselabs.DnaEngine.Editor;

_ = GameEditor.Create(device, window).TryGetValue(out var editor);  // Once, after the device claims the window

editor?.HandleEvent(e);                                             // In OnEvent

editor?.BeginFrame(deltaTime);                                      // Each frame. Your own tools can come after it
editor?.Draw(commandBuffer, swapchainTexture);                      // After the game's render pass; null if there's no swapchain texture
```

In Debug, it runs `assetyard watch` for the game's project, so you don't have to: [install Assetyard](../src/cs/production/Assetyard/Assetyard.Tool/README.md) in the repository or on your computer. `src/cs/games/Diorama` in this repository uses the editor; F1 shows and hides it.

## Your own tools

With the editor, add them between its `BeginFrame` and `Draw`. Without it, use `ImGuiOverlay` in the same way:

```csharp
using bottlenoselabs.ImGui;
using bottlenoselabs.DnaEngine.ImGui;

// Once, after the device claims the window. The path is optional: where to save the positions of the tools' windows
_ = ImGuiOverlay.Create(device, window, settingsPath).TryGetValue(out var overlay);

overlay?.HandleEvent(e);                        // In OnEvent

if (overlay != null)
{
    overlay.BeginFrame(deltaTime);              // Each frame, before the tools
    Gui.DockSpaceOverMainWindow();              // Optional: lets windows dock to the sides of the game
    if (Gui.Begin("Tools"))
    {
        Gui.Checkbox("Pause", ref isPaused);
        Gui.Image(overlay.GetTexture(texture), new Vector2(128, 128));  // One of the game's textures
    }

    Gui.End();
    overlay.Draw(commandBuffer, swapchainTexture);  // After the game's render pass; null if there's no swapchain texture
}
```

`Gui` has the controls that are used most. For the others, `bottlenoselabs.ImGui.Interop` has ImGui's C API.

Windows can be dragged out of the game's on Windows, macOS and X11. Wayland doesn't let programs place their windows, so there they stay inside.

## Release builds

Release builds don't have ImGui's native library, so players don't download it. `Create` gives an error there, with `ErrorCode.NativeLibraryMissing`, and logs a warning, and the game goes on without its tools. C# that a game doesn't use isn't part of it either: NativeAOT leaves it out.

To have the tools in Release too, set `IsEnabledImGui`:

```xml
<PropertyGroup>
  <IsEnabledImGui>true</IsEnabledImGui>
</PropertyGroup>
```

Such a build, as for a play test, has the [developer commands and the developer menu](games.md#builds-with-developer-commands) too.

## The developer menu

The [developer menu](games.md#the-developer-menu), in `bottlenoselabs.DnaEngine.UI`, changes the game while it runs, also in a play test: it has the game's commands on pages, for the keyboard or a gamepad, and a console with what the game logged. It doesn't need ImGui.
