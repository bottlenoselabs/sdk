# Game tools

Tools shown over your game while it runs, for making it: an editor for its assets, models and entities, and your own with [Dear ImGui](https://github.com/ocornut/imgui). They're in the `bottlenoselabs.DnaEngine` and `bottlenoselabs.DnaEngine.Editor` packages, which every game has.

They work with a game that draws with the engine's GPU API, and with one that draws with a window's `Renderer2D`, which has no model viewer.

## The editor

`bottlenoselabs.DnaEngine.Editor` has five tools so far:

- **Assets:** which are cooking, the errors of those that can't be cooked, and a button to cook one again.
- **Models:** any of the game's cooked models, to turn with the mouse and zoom with its wheel, with its animations and shape keys. It has its own copy of the model and its own shaders, so it doesn't change the game.
- **Entities:** the [entities](games.md#entities) in the game's `World`, with their children under them, and the components of the one you choose, to change while the game runs. See [below](#the-entities-tool).
- **Frame capture:** a button that [captures the next frame for a GPU debugger](games.md#capturing-a-frame-for-a-gpu-debugger), and buttons that open the capture and show its folder. It's there when the GPU device can capture frames, which is on macOS for now.
- **Performance:** how long frames take, how long each of the world's systems takes, and how much memory the game uses. See [below](#the-performance-tool).

```csharp
using bottlenoselabs.DnaEngine.Editor;

_ = GameEditor.Create(device, window).TryGetValue(out var editor);  // Once, after the device claims the window
_ = GameEditor.Create(window).TryGetValue(out var editor);          // Or this, for a window with a Renderer2D

return editor?.HandleEvent(e) == true;                              // In OnPreviewEvent: true for what the editor used

editor?.BeginFrame(deltaTime);                                      // Each frame. Your own tools can come after it
editor?.Draw(commandBuffer, swapchainTexture);                      // After the game's render pass; null if there's no swapchain texture
editor?.Draw(renderer);                                             // Or this, before renderer.Present()
```

F1 shows and hides the editor; set `IsShown` for how it starts. `HandleEvent` returns `true` for an event that the editor used, such as a click on one of its windows or a key typed into one of its fields, so `OnPreviewEvent` keeps it from the game. The **Assets** tool is there for a game with assets. In Debug, once it's open, it runs `assetyard watch` for the game's project, so you don't have to: [install Assetyard](../src/cs/production/Assetyard/Assetyard.Tool/README.md) in the repository or on your computer. Every game in `src/cs/games` in this repository has the editor: Diorama shows it from the start, and the others when you press F1.

### The entities tool

The window's title has how many entities the world has, such as **Entities (1,204)**, also when the window is collapsed. An entity is listed by its [name](games.md#names), or by its number, such as `#12`, with its components after it. Type in the filter to find entities by name or component, at any depth. Choose one to see its components below the list, each with its fields:

- numbers, `bool`s, vectors, `TimeSpan`s (in seconds), enums, colors and `StringName`s, to change;
- a `Transform3D` as a position, a rotation in degrees and a scale, and a `Transform2D` as a position, an angle and a scale;
- an `Entity`, as a button that chooses it, and the entity's parent and relationships the same way.

`WorldTransform3D` and `WorldTransform2D` are shown but can't be changed, because the world works them out each frame. The world's singletons are at the bottom, under **Singletons**. The name field gives the entity a name, and **Destroy** destroys it.

Changes are made on the main thread, through the world, so they wait for the systems that use the component, as `World.Get` does. To choose an entity from the game, such as the player at the start, set `editor.SelectedEntity`.

The fields come from a source generator in `bottlenoselabs.DnaEngine`, so the tool doesn't use reflection and makes no garbage. It finds the components that the game uses with the world, such as in `World.Create` and `World.Set`, and in its systems, and their public fields and properties. Fields of other types show their type. A component that the game only uses through generic code of its own isn't found, and shows no fields.

### The performance tool

- **Frames:** how long a frame takes, as the average of the last 240, how many that is a second, and the slowest of them, with a plot. For a game that draws with the GPU API, it also has the time without the wait for the screen, and **Wait for the screen (vsync)** turns that wait off, to see how fast the game is when the screen doesn't hold it back.
- **Systems:** each [system](games.md#entities) that ran, the world's own too, such as the one that works out the transforms. For each, it has the milliseconds a frame that the system took on all threads together, the milliseconds that applying its changes took on the main thread, and how many chunks of entities it went through. **All** is their sum.
- **Memory:** the game's RAM, how much of it is C# objects and how much is native, when garbage was collected, how many bytes a second the game allocates in C#, and how much of the GPU's memory it uses, each over the last minute. **Budgets** is how much of the engine's own [memory](games.md#memory) is used, over the last minute too, and **Memory budgets** has how much of each budget is used, the most it used, and its limit, with a warning when the game is over budget.

A system's time is what its threads took together, so with four threads at work it's up to four times what the frame waited for it. The times are smoothed over the last frames, and a system leaves the list 120 frames after it last ran. A system that asks for [what changed](games.md#entities) goes through fewer chunks when less changed, which shows here.

The world only measures its systems while the tool is open, and the editor measures nothing while it's hidden. The GPU's memory is only [measured on macOS](games.md#how-much-gpu-memory-the-game-uses) for now. In a game whose frames make no garbage, the bytes allocated a second stay at 0: the tool makes none itself.

## Your own tools

With the editor, add them between its `BeginFrame` and `Draw`. Without it, use `ImGuiOverlay` in the same way:

```csharp
using bottlenoselabs.ImGui;
using bottlenoselabs.DnaEngine.ImGui;

// Once, after the device claims the window, or ImGuiOverlay.Create(window, settingsPath) for a window with a Renderer2D.
// The path is optional: where to save the positions of the tools' windows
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
    overlay.Draw(commandBuffer, swapchainTexture);  // After the game's render pass; null if there's no swapchain texture, or overlay.Draw(renderer)
}
```

`Gui` has the controls that are used most. For the others, `bottlenoselabs.ImGui.Interop` has ImGui's C API.

Windows can be dragged out of the game's on Windows, macOS and X11, with the GPU API. Wayland doesn't let programs place their windows, and a `Renderer2D` draws in one window, so there they stay inside. `GetTexture` is for the GPU API.

## Release builds

Release builds don't have ImGui's native library, so players don't download it. `Create` gives an error there, with `ErrorCode.NativeLibraryMissing`, and the game goes on without its tools. NativeAOT leaves out the tools' C# too, and the code generated for the entities tool. A build that has ImGui but can't load its library logs a warning.

To have the tools in Release too, set `IsEnabledImGui`:

```xml
<PropertyGroup>
  <IsEnabledImGui>true</IsEnabledImGui>
</PropertyGroup>
```

Such a build, as for a play test, has the [developer commands and the developer menu](games.md#builds-with-developer-commands) too.

To set it for several games at once, put it in a `Directory.Build.props` file in a folder above them. This repository's own games, in `src/cs/games`, have the tools in Release builds, because they're examples and games to measure the engine with, and not games that players download.

## The developer menu

The [developer menu](games.md#the-developer-menu), in `bottlenoselabs.DnaEngine.UI`, changes the game while it runs, also in a play test: it has the game's commands on pages, for the keyboard or a gamepad, and a console with what the game logged. It doesn't need ImGui.
