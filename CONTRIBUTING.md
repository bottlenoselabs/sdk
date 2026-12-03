# Contributing

Thanks for helping. This page explains how the repository is laid out, how the SDKs work, and how to test and release a change.

Bugs and ideas go in [issues](https://github.com/bottlenoselabs/sdk/issues). For anything bigger than a small fix, open an issue first so we can agree on the approach.

## Layout

```text
.github/
  workflows/cs-build.yml, cs-game-publish.yml   Reusable workflows, for other repositories
  actions/cs-release/                           The release action, for other repositories
  workflows/main.yml, release.yml               This repository's own CI, which uses the reusable workflows and the action
bindgen/SDL/             Generates the SDL C# bindings (bindgen.sh, with c2ffi and c2cs from dotnet-tools.json)
bindgen/ImGui/           Generates the Dear ImGui C# bindings, the same way
bindgen/Blender/         Generates the C# classes for Blender's modifiers (bindgen.sh)
ext/
  SDL/                   SDL's C source, a Git submodule pinned to an SDL release
  build-sdl.sh           Builds the native SDL library into lib/<runtime identifier>/
  SDL_shadercross/       SDL_shadercross's source, a Git submodule: the shader compiler games use when they build
  build-shadercross.sh   Builds the SDL_shadercross tool into lib/shadercross/<platform>/; test-shadercross.sh checks it
  imgui/                 Dear ImGui's C++ source, a Git submodule pinned to a release of its docking branch
  dcimgui/               A C API for ImGui, copied from a dear_bindings release for the same ImGui version
  build-imgui.sh         Builds both as one native library into lib/<runtime identifier>/
src/bash/
  host-rid.sh            This computer's .NET runtime identifier (HOST_RID), for other scripts to source
src/cs/
  production/
    Sdk/                 The MSBuild SDKs
      Content/             Shared settings for every SDK. Each package has a copy of them, as content/
        Sdk.props          Imported before the project file
        Sdk.targets        Imported after Microsoft.NET.Sdk's targets
        CodeAnalysis/      Analyzers and code style rules
        Compilation/       NativeAOT for Release (trimming for WebAssembly)
        GameApp/           Game settings and platform packaging (used by Sdk.GameApp only)
        Publish/           Publish settings (used by Sdk.GameApp, Sdk.WebApi and Sdk.Tool)
        Tests/             xUnit and settings for tests (used by Sdk.Tests, and by this repository's own tests)
        Tool/              Settings for command line tools (used by Sdk.Tool only)
        WebApp/            Blazor WebAssembly and MudBlazor (used by Sdk.WebApp only)
        NuGet/             Package defaults
      Sdk.Library/Sdk/     The entry points MSBuild imports for bottlenoselabs.Sdk.Library
      Sdk.Tool/Sdk/        The entry points for bottlenoselabs.Sdk.Tool
      Sdk.Tests/Sdk/       The entry points for bottlenoselabs.Sdk.Tests
      Sdk.WebApi/Sdk/      The entry points for bottlenoselabs.Sdk.WebApi
      Sdk.WebApp/Sdk/      The entry points for bottlenoselabs.Sdk.WebApp
      Sdk.GameApp/Sdk/     The entry points for bottlenoselabs.Sdk.GameApp
      SdkPackage.targets   How the SDK packages are packed
    Engine/              What games are made of: SDL for C#, and what builds on it
      SDL/                 bottlenoselabs.SDL: the idiomatic C# API for SDL ("safe" API)
        Interop/           The bindings ("unsafe" API), 1:1 with SDL's C API; Generated/ is written by bindgen
      SDL.Generators/      Source generators that bottlenoselabs.SDL carries as analyzers: [GpuVertex]
      SDL.ImGui/           bottlenoselabs.SDL.ImGui: shows ImGui over a game, for development tools. Not a package yet
      SDL.Models3D.Gltf/   bottlenoselabs.SDL.Models3D.Gltf: loads 3D models from .glb files, with SDL's public API only
      SDL.Native/          bottlenoselabs.SDL.Native: the native SDL library for every platform
      SDL.ShaderCross.Native/  bottlenoselabs.SDL.ShaderCross.Native: the native SDL_shadercross library for every platform
      SDL.Testing/         bottlenoselabs.SDL.Testing: runs a game from a test or a script, with input and screenshots. Not a package yet
      GameEditor/          bottlenoselabs.GameEditor: tools for making a game, shown over it while it runs. Not a package yet
      ImGui/               bottlenoselabs.ImGui: Dear ImGui for C#: Gui has controls, and Interop the bindings; Interop/Generated/ is written by bindgen. Not a package yet
    Assetyard/           Cooks a game's assets, such as shaders and models
      Assetyard.Tool/      bottlenoselabs.Assetyard: the .NET tool, which is the assetyard command
      Assetyard.Models3D.Blender/  bottlenoselabs.Assetyard.Models3D.Blender: the library C# model scripts use; Generated/ is written by bindgen
    Templates/           bottlenoselabs.Templates: the bl-game, bl-webapp and bl-lib templates
  games/                 Small games for trying out the GameApp SDK and SDL from source: Paddles, Lava for shader hot reload, and Diorama for 3D models
  tests/SDL.Tests/       Unit tests for SDL and its source generators, from source: `dotnet test` in src/cs
  tests/SDL.Models3D.Gltf.Tests/  Unit tests for SDL.Models3D.Gltf, from source
  tests/SDL.ImGui.Tests/ Unit tests for SDL.ImGui, from source
  tests/SDL.Testing.Tests/  Tests for SDL.Testing, and with it for the games, which they play; skipped without the native library in lib/
  tests/SDL.Testing.Tests.Game/  A game for them that writes down the events it gets
  tests/GameEditor.Tests/  Unit tests for GameEditor, from source
  tests/ImGui.Tests/     Unit tests for ImGui and its bindings; skipped without the native library in lib/
  tests/Assetyard.Models3D.Blender.Tests/  Unit tests for Assetyard.Models3D.Blender; some need Blender, and are skipped without it
  tests/Consumers/       Test projects that use the packed SDKs, and test.sh
  tests/Assetyard/       Raw assets for Assetyard to cook, and test.sh, which installs the packed tool and runs it
  tests/ShaderCrossNative/  An app that compiles a shader with the packed SDL.ShaderCross.Native, and test.sh
docs/                    Documentation
```

## How the SDKs work

Each package is an [MSBuild project SDK](https://learn.microsoft.com/visualstudio/msbuild/how-to-use-project-sdk). When a project says `<Project Sdk="bottlenoselabs.Sdk.GameApp">`, MSBuild finds the package version in `global.json`, downloads it from NuGet, and imports its `Sdk/Sdk.props` before the project file and its `Sdk/Sdk.targets` after it.

Our entry points wrap a Microsoft SDK and add our files around it:

```mermaid
flowchart TB
    subgraph props ["Sdk/Sdk.props: before the project file"]
        A["content/Sdk.props<br/>shared settings"] --> B["content/GameApp/GameApp.props<br/>(GameApp only)"]
        B --> C["Microsoft.NET.Sdk props"]
    end
    C --> P["Your .csproj"]
    P --> D
    subgraph targets ["Sdk/Sdk.targets: after the project file"]
        D["content/GameApp/GameApp.Early.targets<br/>(GameApp only)"] --> D2["content/Publish/Publish.Early.targets<br/>(GameApp, WebApi and Tool)"]
        D2 --> E["content/Compilation/Compilation.targets"]
        E --> F["Microsoft.NET.Sdk targets"]
        F --> G["content/Sdk.targets"]
        G --> H["content/GameApp/GameApp.targets<br/>(GameApp only)"]
    end
```

Where a setting goes depends on what it needs:

| Put it in | When the setting | Example |
| --- | --- | --- |
| `*.props` | Is a plain default the project can override | `Nullable`, `InvariantGlobalization` |
| `Compilation.targets`, `GameApp.Early.targets`, `Publish.Early.targets` | Depends on the project file (`OutputType`, `Configuration`), and Microsoft's targets must see it | `PublishAot` for executables in Release |
| `Sdk.targets`, `GameApp.targets` | Needs everything Microsoft's targets computed, or adds targets and items | Copying assets, packaging after publish |

In the early targets, only set a property when it's empty (`Condition=" '$(PublishAot)' == '' "`), so the project's own value still wins.

Every package carries a copy of `Sdk/Content/` as `content/`, so a project only needs the one package it uses. This repository's own projects use `Microsoft.NET.Sdk` and import the shared files directly through `src/cs/Directory.Build.props`. Its test projects, those named `*.Tests`, also get the settings of `Sdk.Tests`, through `src/cs/tests/Directory.Build.props`.

The SDKs must never put Bottlenose Labs' name on other people's projects: no company, authors, copyright, package ID prefix, icon or file header by default. This repository sets its own identity in `src/cs/Directory.Build.props` and `.editorconfig`, the same way any other organization would. The tests fail if that identity leaks into a consumer project or into a repository created from a template.

## Testing

```bash
./src/cs/tests/Consumers/test.sh
```

The script:

1. packs all the packages into `nupkg/`;
2. builds one consumer project per SDK against them, in Debug and Release. A target in `tests/Consumers/Directory.Build.targets` fails the build when a property isn't what the SDK promises;
3. runs the tests of the test consumer, publishes the tool and game consumers with NativeAOT, checks the macOS `.app` or Linux `.AppDir`, and runs them. The game reads a file from its assets folder;
4. creates a repository from each template in a temporary folder, builds it in Debug and Release, and publishes and runs the game.

When you add or change a setting, add a check for it to `Directory.Build.targets`.

Unit tests, for SDL, its source generators and the 3D model libraries, run with `dotnet test` from `src/cs`. CI runs them after the build. They also play the games, without showing a window: see [Testing games](#testing-games).

CI runs the script on Windows and Linux for every pull request, and on macOS too after a merge to `main`: macOS runners are scarce on GitHub's free plan and pull requests could wait for one for a long time. Windows and macOS run it with `TEST_SCOPE=platform`, which only runs what depends on the operating system (the tool, web API and game consumers: NativeAOT, platform packaging and native libraries); the web app and the templates are the same on every operating system, so only Linux runs them. Every operating system also runs `src/cs/tests/Assetyard/test.sh`, with its own SDL_shadercross. CI publishes the game consumer with `cs-game-publish.yml` on Linux and runs the AppImage it produces. Pull requests that only change docs (`*.md`, `docs/`) skip CI. If a macOS job on `main` is cancelled because no runner picked it up, rerun the failed jobs later.

To lint workflows, use [actionlint](https://github.com/rhysd/actionlint).

### Trying changes in a game

`src/cs/games/Paddles` is a small game: two paddles and a ball. It uses `bottlenoselabs.Sdk.GameApp` and SDL from source, not from packages, so changes to either show up the next time you run it, without packing:

```bash
ext/build-sdl.sh                          # Once: the native SDL library for this computer, in lib/
dotnet run --project src/cs/games/Paddles
```

The left paddle is W and S; the right is the arrow keys, or the computer until someone presses one. Space serves and Escape quits.

`--frames <count>` lets the computer play both sides for that many frames, then prints the score and quits: CI runs it for 600 frames with `SDL_VIDEODRIVER=dummy`. Add `--screenshot <file.bmp>` to save the last frame.

Its project file imports `production/Sdk/Sdk.GameApp/Sdk/` by path instead of `<Project Sdk="...">`. `games/Directory.Build.props` and `Directory.Build.targets` swap the SDL package for project references and copy the native library from `lib/`.

`src/cs/games/Lava` draws one shader over its window with SDL's GPU API, for trying Assetyard and hot reload. It needs a GPU, so CI only builds it and cooks its shaders:

```bash
ext/build-shadercross.sh                                                # Once: SDL_shadercross, in lib/shadercross/
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- watch src/cs/games/Lava
dotnet run --project src/cs/games/Lava                                  # In another terminal; then edit Assets/Raw/Shaders/
```

`src/cs/games/Diorama` draws an animated 3D model made by a C# script, for trying `SDL.Models3D.Gltf` and models' hot reload. It needs a GPU, and [Blender](https://www.blender.org) to cook the model, so CI only builds it and cooks its shaders:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- watch src/cs/games/Diorama
dotnet run --project src/cs/games/Diorama                               # In another terminal; then edit Assets/Raw/Models/Diorama.model.cs
```

Add `-- --screenshot <file.bmp>` to save one frame and quit, or `-- --no-hot-reload` to keep the assets it started with.

## SDL

SDL's C source is in the `ext/SDL` submodule, pinned to an SDL release. You only need it to build the native library; clone it with:

```bash
git submodule update --init --depth 1 ext/SDL
```

Build the native library for your computer with `ext/build-sdl.sh`. It writes `lib/<runtime identifier>/` (for example `lib/osx-arm64/libSDL3.dylib`), which `SDL.Native` packs as `runtimes/<runtime identifier>/native/`. Platforms you haven't built are left out of a local package. You need CMake and a C compiler; on Linux, also [SDL's development packages](https://wiki.libsdl.org/SDL3/README-linux).

In CI, `.github/workflows/sdl-native.yml` builds all six platforms, each only when its inputs change: the SDL commit and the build script. A finished build comes from the store (below), then an Actions cache, and only then a build. Both are read and written on Linux, so a stored or cached platform doesn't wait for a Windows or macOS runner. Jobs that pack SDL download those builds and put them in `lib/` with `ext/sdl-native-artifacts.sh`.

Every game references `bottlenoselabs.SDL`, so `src/cs/tests/Consumers/test.sh` needs your computer's SDL library in `lib/`: run `ext/build-sdl.sh` once first. The test games run SDL with its dummy video driver, so no window opens.

The C# bindings in `src/cs/production/Engine/SDL/Interop/Generated/` are generated from the same headers by `bindgen/SDL/bindgen.sh`: `extract` reads SDL's C API with clang for each platform (c2ffi), `merge` combines them, and `generate` writes the C# code (c2cs). Each operating system can only extract its own platforms, so `.github/workflows/sdl-bindgen.yml` does it on Windows, macOS and Linux whenever the bindgen setup or the SDL submodule changes. It fails if the committed bindings differ from what it generates, and uploads the generated files as the `sdl-bindings` artifact; commit those. Don't edit `Generated/` by hand. The bindings are the static class `bottlenoselabs.SDL.Interop` (callers use `using static bottlenoselabs.SDL.Interop;`), and c2cs's runtime helpers such as `CBool` and `CString` are in the namespace `bottlenoselabs.SDL.Runtime`.

To upgrade SDL, check out a newer release tag in the submodule, then commit it together with the regenerated bindings from the `sdl-bindings` artifact:

```bash
git -C ext/SDL fetch --depth 1 origin tag release-<version>
git -C ext/SDL checkout release-<version>
git add ext/SDL
```

## Running games without a window

To try a game without a window in front of what you're doing, such as from a script, set `BOTTLENOSELABS_SDL_HIDDEN=1`, or `ApplicationOptions.IsHidden` in code. The game updates and draws as usual, but never shows a window or comes to the front. It still needs a GPU:

```bash
BOTTLENOSELABS_SDL_HIDDEN=1 dotnet run --project src/cs/games/Diorama   # Runs until Ctrl+C
dotnet run --project src/cs/games/Diorama -- --screenshot diorama.bmp   # Always hidden; saves one frame and quits
```

## Testing games

`src/cs/production/Engine/SDL.Testing` runs a game from a test or a script. It sends the game input, steps it frame by frame, takes screenshots, and asks it things, and never shows a window. The game needs no changes, and can be a NativeAOT build.

To try something out, or to let an AI agent see what its change does, write a script outside of `src/cs` and run it with `dotnet run play.cs`:

```csharp
#:project /path/to/sdk/src/cs/production/Engine/SDL.Testing/SDL.Testing.csproj
using bottlenoselabs.SDL;
using bottlenoselabs.SDL.Testing;

using var game = GameDriver.StartProject("/path/to/sdk/src/cs/games/Paddles");  // Builds it first
game.KeyDown(KeyboardKey.W);
game.Step(30);                                  // Half a second in the game
game.KeyUp(KeyboardKey.W);
game.Step();
Console.WriteLine(game.SendCommand("score"));
game.TakeScreenshot().SavePng("paddles.png");   // Look at it, then go on: add to the script and run it again
```

It goes the same way each time, so to find out where to click, take a screenshot, look at it, and add the next step. A test is the same code with asserts, in `tests/SDL.Testing.Tests`; `PaddlesTests` and `DioramaTests` are examples.

- **Time:** the game stands still until it's stepped. 1/60 of a second passes in the game with each frame, however long the frame takes, so it's much faster than playing. Use `StepUntil` for what happens in the game, and `WaitUntil` for what happens outside of it, such as a file that's cooked: it goes no faster than real time.
- **Input:** keys, text, the mouse and its wheel, touch, and gamepads. `Press`, `Click`, `Drag` and `Tap` step the frames they need. `KeyDown`, `MoveMouse` and others like them only arrive with the next frame. They're events, so SDL's functions that ask what's down now, such as `SDL_GetKeyboardState`, don't see them, except for gamepads.
- **The game's state:** override `OnTestCommand` in the game to answer commands of its own, such as `score`, or to start at a certain level. It's better to check that than pixels, which aren't quite the same on each GPU.
- **Saved games and settings:** the game would use the ones of whoever runs the test. Check `Application.IsTesting` to leave them alone, as Diorama does with its tools' positions.
- **When it goes wrong:** the exception has the game's exit code and the last it wrote to the console.

Games with SDL's GPU API need a GPU, so those tests are skipped in CI. The others run there with SDL's dummy video driver, as here:

```bash
cd src/cs
dotnet test --project tests/SDL.Testing.Tests
SDL_VIDEODRIVER=dummy dotnet test --project tests/SDL.Testing.Tests     # As in CI, without a GPU
```

The test and the game talk over a named pipe, whose name is in the environment variable `BOTTLENOSELABS_SDL_TEST_PIPE`. The game's side is `src/cs/production/Engine/SDL/Testing`. When the commands change, change `TestProtocol.Version`.

## ImGui

[Dear ImGui](https://github.com/ocornut/imgui) is in the `ext/imgui` submodule. It's C++, which C# can't call, so `ext/dcimgui` has a C API for it, copied from a [dear_bindings](https://github.com/dearimgui/dear_bindings) release. Build both as one native library, then run the tests:

```bash
git submodule update --init --depth 1 ext/imgui
ext/build-imgui.sh
cd src/cs && dotnet test --project tests/ImGui.Tests
```

`bindgen/ImGui/bindgen.sh` generates the bindings in `src/cs/production/Engine/ImGui/Interop/Generated/` with the same steps as SDL's, and `.github/workflows/imgui-bindgen.yml` checks them on each platform. It leaves out the functions with a C format string, such as `ImGui_Text`, because C# can't pass variable arguments to them safely. Use the ones that take plain text, such as `ImGui_TextUnformatted`.

`src/cs/production/Engine/ImGui` has those bindings, and `Gui`: controls that take C# strings and `ref` values instead of pointers. Add controls there as tools need them. It doesn't know SDL.

`src/cs/production/Engine/SDL.ImGui` is only for what needs both: it gives ImGui SDL's input, opens its windows, and draws it with SDL's GPU API. Diorama's tools use it; F1 shows and hides them. In a game:

```csharp
// Once, after the device claims the window. The path is optional: where to save the positions of the tools' windows
ImGuiOverlay.TryCreate(device, window, out var overlay, settingsPath);

overlay.HandleEvent(e);                         // In OnEvent

overlay.BeginFrame(deltaTime);                  // Each frame, before the tools
Gui.DockSpaceOverMainWindow();                  // Optional: lets windows dock to the sides of the game
if (Gui.Begin("Tools"))
{
    Gui.Checkbox("Pause", ref isPaused);
    Gui.Image(overlay.GetTexture(texture), new Vector2(128, 128));  // One of the game's textures
}

Gui.End();
overlay.Draw(commandBuffer, swapchainTexture);  // After the game's render pass; null if there's no swapchain texture
```

Windows can be dragged out of the game's on Windows, macOS and X11. Wayland doesn't let programs place their windows, so there they stay inside.

Its shaders are cooked by Assetyard, and the cooked files are committed, so they're part of its assembly. After changing them in `Assets/Raw`, cook them again:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/production/Engine/SDL.ImGui
```

To upgrade ImGui, check out a newer `-docking` tag in the submodule, copy `dcimgui.h` and `dcimgui.cpp` from the dear_bindings release for that version, and update the versions in `ext/dcimgui/README.md` and `ImGui.Tests`. Commit it all together with the regenerated bindings.

## GameEditor

`src/cs/production/Engine/GameEditor` shows tools for making a game over it, with `SDL.ImGui`. So far there are two. Diorama uses them; F1 shows and hides them:

- **Assets:** which are cooking, the errors of those that can't be cooked, and a button to cook one again.
- **Models:** any of the game's cooked models, to turn with the mouse and zoom with its wheel, with its animations and shape keys. It has its own copy of the model and its own shaders, so it doesn't change the game.

In a game, `Editor` is used like `ImGuiOverlay`:

```csharp
Editor.TryCreate(device, window, out var editor);  // Once, after the device claims the window

editor.HandleEvent(e);                             // In OnEvent

editor.BeginFrame(deltaTime);                      // Each frame. The game's own tools can come after it
editor.Draw(commandBuffer, swapchainTexture);      // After the game's render pass
```

In Debug, it runs `assetyard watch --json` for the game's project, in a process of its own, and reads a line of JSON for each thing that happens. Those lines are `LogEvent` in Assetyard and `AssetyardEvent` in GameEditor: change them together. Assetyard stops when its input is closed, so it doesn't outlive a game that crashes.

The model viewer's shaders are cooked and committed like `SDL.ImGui`'s. They began as copies of Diorama's. After changing them in `Assets/Raw`, cook them again:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/production/Engine/GameEditor
```

## Assetyard

`src/cs/production/Assetyard/Assetyard.Tool` is a .NET tool that cooks a game's assets, from `Assets/Raw` into `Assets/Cooked` with the same folders and file names: `assetyard cook` once, or `assetyard watch` while the game runs. It compiles shaders with SDL_shadercross (see below), and cooks models by running `Blender/cook_model.py` in the computer's Blender, which isn't in the packages. A C# model script runs first: `Model.Save` writes the model as JSON, and `Blender/model.py` makes it in Blender. When that JSON changes, change `Format` in `Model.cs`, `FORMAT` in `model.py`, and the check in `test.sh`. Files with nothing to cook are copied as they are. Its README explains how games use it.

It's packed as one package per platform, plus a small one that points to them, so `dotnet tool install` downloads only the user's platform. Each platform package carries that platform's SDL_shadercross from `lib/shadercross/`, in `shadercross/` next to the tool. The packages are framework-dependent, so all six pack on any computer: a local pack only has SDL_shadercross for the platforms in `lib/shadercross/`, and releases set `RequireShaderCrossTools` to fail unless every package has its own.

To try it from source, build it and run `dotnet artifacts/bin/Assetyard.Tool/debug/Assetyard.dll cook <folder>`. To try it as users install it, pack it and run `src/cs/tests/Assetyard/test.sh`, which CI also runs for Linux x64. CI has no Blender, so it only runs the model scripts, and skips cooking them: run the script on a computer with Blender after changing that.

```bash
ext/build-shadercross.sh                          # Once: SDL_shadercross for this computer, in lib/shadercross/
dotnet pack src/cs/production/Assetyard/Assetyard.Tool
dotnet pack src/cs/production/Assetyard/Assetyard.Models3D.Blender
src/cs/tests/Assetyard/test.sh
```

### Blender's modifiers

`src/cs/production/Assetyard/Assetyard.Models3D.Blender` has a C# class for each of Blender's modifiers that a script can use with settings alone. Blender has no C API to generate them from, but it describes its own API while it runs, which it calls RNA. `bindgen/Blender/bindgen.sh` works in two steps:

```bash
bindgen/Blender/bindgen.sh extract     # Read the modifiers of this computer's Blender into bindgen/Blender/rna.json
bindgen/Blender/bindgen.sh generate    # Write the C# classes from rna.json; doesn't need Blender
```

Don't edit `Generated/` by hand. Commit it together with `rna.json`; CI fails if they don't match. The modifiers that are left out, and why, are at the top of `generate.cs`. Blender's descriptions of its settings are left out too: they're text from its GPL source, and this repository is MIT.

To upgrade Blender, run both steps with the new version, then `dotnet test --project tests/Assetyard.Models3D.Blender.Tests` from `src/cs`. It sets every setting of every modifier, and checks in Blender that each one arrives. CI has no Blender and skips that test, so run it on your computer.

## SDL_shadercross

[SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross) compiles HLSL shaders to the formats SDL's GPU API needs: SPIR-V (Vulkan), MSL (Metal) and DXIL (Direct3D 12). It also writes a JSON file per shader with the resource counts SDL needs to create it. It's in the `ext/SDL_shadercross` submodule, pinned to a commit, because it has no releases.

Build its command line tool for your computer with `ext/build-shadercross.sh`, and check it with `ext/test-shadercross.sh`. It writes `lib/shadercross/<platform>/`: the tool and the libraries it loads, set up to find each other in that folder. `osx` is one universal build for Apple Silicon and Intel Macs. You need CMake and a C/C++ compiler; on Linux, also patchelf. The script prints the submodule commands it needs.

The slow part is DirectXShaderCompiler (DXC), which it uses for HLSL. On Windows the script downloads Microsoft's prebuilt DXC. On macOS and Linux it builds DXC from source: more than 10 minutes on a fast computer, and much longer on a CI runner. Microsoft publishes no DXC for macOS or Linux Arm64, and its Linux x64 build needs glibc 2.38, newer than the Ubuntu 22.04 that CI builds Linux on so the tool also runs on older distributions.

The same folder is also packed as `bottlenoselabs.SDL.ShaderCross.Native`, for apps that compile shaders while they run: the libraries, without the tool or SDL, in `runtimes/<rid>/native/`. It depends on `bottlenoselabs.SDL.Native`, and uses the same runtime identifiers, so in an app's output SDL_shadercross finds SDL next to itself and there's one SDL. For that, `ext/build-shadercross.sh` names the libraries as .NET and SDL.Native do: `libSDL3.dylib` and `libSDL3_shadercross.dylib`, not `libSDL3.0.dylib`, and `libSDL3.so`, not `libSDL3.so.0`. The macOS build is universal, so it's packed for both `osx-arm64` and `osx-x64`. To try it, pack `SDL.Native` and `SDL.ShaderCross.Native`, then run `src/cs/tests/ShaderCrossNative/test.sh`.

In CI, `.github/workflows/shadercross-native.yml` builds all five platforms, each only when its inputs change: the SDL_shadercross commit and the build script, but not SDL's commit, so updating SDL doesn't build DXC again. Like SDL, a finished build comes from the store, then an Actions cache, and only then a build; each one that passes is saved, even when another platform fails. The macOS build takes about 40 minutes, so it's worth not repeating.

### The store of native builds

Actions caches are deleted after 7 days unused, and a branch can't read another branch's caches, except the default branch's. So CI also keeps every finished native build as an asset of one GitHub release in this repository, `native-builds`: one `.tar.gz` per platform, named after a hash of its inputs, with `ext/native-store.sh`. Release assets never expire and every branch can read them, so a build is only repeated when its inputs change, and the macOS runners, which are scarce, are only needed then.

Only runs on the default branch write to the store, including builds they found only in a cache. Pull requests only read it, so code that wasn't reviewed never puts binaries there. The `native-builds` release isn't a release of this repository; it's marked as a pre-release.

SDL_shadercross has the same policy as SDL: no generative AI in contributions to it. Don't change `ext/SDL_shadercross`, and don't send it changes made with AI tools.

## Releasing

Releases are published to NuGet.org by the **Release** workflow (`release.yml`), run by hand from the Actions tab on `main`. It uses NuGet trusted publishing; the policy on NuGet.org names `release.yml`. It doesn't build or test again: it checks that the **Main** workflow passed for the same commit on `main`, and packs with the native SDL libraries from that run. Wait for Main to pass before you release. It packs the SDKs, SDL and the templates with one version (by default today's date, for example `2026.11.27`), pushes them to NuGet.org, and creates a GitHub release with the tag `v<version>`. Other repositories pin the reusable workflows to that tag.
