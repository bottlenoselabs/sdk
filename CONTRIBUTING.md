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
bindgen/SDL_ttf/         Generates the SDL_ttf C# bindings, the same way
bindgen/ImGui/           Generates the Dear ImGui C# bindings, the same way
bindgen/Blender/         Generates the C# classes for Blender's modifiers (bindgen.sh)
ext/
  SDL/                   SDL's C source, a Git submodule pinned to an SDL release
  build-sdl.sh           Builds the native SDL library into lib/<runtime identifier>/SDL/
  SDL_ttf/               SDL_ttf's source, a Git submodule pinned to a release: text with fonts
  build-ttf.sh           Builds the native SDL_ttf library into lib/<runtime identifier>/SDL_ttf/
  SDL_shadercross/       SDL_shadercross's source, a Git submodule: the shader compiler games use when they build
  build-shadercross.sh   Builds the SDL_shadercross tool into lib/<runtime identifier>/SDL_shadercross/; test-shadercross.sh checks it
  imgui/                 Dear ImGui's C++ source, a Git submodule pinned to a release of its docking branch
  dcimgui/               A C API for ImGui, copied from a dear_bindings release for the same ImGui version
  build-imgui.sh         Builds both as one native library into lib/<runtime identifier>/imgui/
  msdf-atlas-gen/        msdf-atlas-gen's source, a Git submodule pinned to a release: Assetyard's font cooker
  build-msdf.sh          Builds the msdf-atlas-gen tool into lib/<runtime identifier>/msdf-atlas-gen/
  native-artifacts.sh    Puts what CI built into lib/, from its artifacts
src/bash/
  host-rid.sh            This computer's .NET runtime identifier (HOST_RID), for other scripts to source
src/cs/
  production/
    Sdks/                The MSBuild SDKs, and templates that use them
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
      Sdk.Analyzers/       Our own code style rules. In every SDK package
      Sdk.Analyzers.CodeFixes/  Their fixes, for editors and `dotnet format`. In every SDK package
      SdkPackage.targets   How the SDK packages are packed
      Templates/           bottlenoselabs.Templates: the bl-game, bl-webapp and bl-lib templates
    GameEngine/          What games are made of: SDL for C#, and what builds on it
      Engine/              bottlenoselabs.GameEngine: the package with the assemblies of the projects below that say so, and ImGui's native library
      SDL/                 bottlenoselabs.SDL: the idiomatic C# API for SDL ("safe" API)
        Interop/           The bindings ("unsafe" API), 1:1 with SDL's C API; Generated/ is written by bindgen
      SDL.Generators/      Source generators that bottlenoselabs.SDL carries as analyzers: [GpuVertex]
      SDL.ImGui/           bottlenoselabs.SDL.ImGui: shows ImGui over a game, for development tools. In the GameEngine package
      SDL.Models3D.Gltf/   bottlenoselabs.SDL.Models3D.Gltf: loads 3D models from .glb files, with SDL's public API only. In the GameEngine package
      SDL.Native/          bottlenoselabs.SDL.Native: the native SDL library for every platform
      SDL.ShaderCross.Native/  bottlenoselabs.SDL.ShaderCross.Native: the native SDL_shadercross library for every platform
      SDL.Testing/         bottlenoselabs.SDL.Testing: runs a game from a test or a script, with input and screenshots. In the GameEngine package
      SDL.Ttf/             bottlenoselabs.SDL.Ttf: SDL_ttf for C#, with its native library, and text drawn with the GPU; Interop/Generated/ is written by bindgen
      SDL.UI/              bottlenoselabs.SDL.UI: user interfaces for games, such as menus and HUDs, on the screen or in a 3D world
      Editor/              bottlenoselabs.GameEngine.Editor: tools for making a game, shown over it while it runs. In the GameEngine package
      ImGui/               bottlenoselabs.ImGui: Dear ImGui for C#: Gui has controls, and Interop the bindings; Interop/Generated/ is written by bindgen. In the GameEngine package
    Assetyard/           Cooks a game's assets, such as shaders and models
      Assetyard.Tool/      bottlenoselabs.Assetyard: the .NET tool, which is the assetyard command
      Assetyard.Models3D.Blender/  bottlenoselabs.Assetyard.Models3D.Blender: the library C# model scripts use; Generated/ is written by bindgen
      Assetyard.Shaders/   bottlenoselabs.Assetyard.Shaders: the library shaders in C# use
      Assetyard.Shaders.Analyzers/  The analyzer for those shaders, and their translation to HLSL. In the Assetyard.Shaders package
  examples/SDL.Gpu/      Small examples of SDL's GPU API, with their shaders in C#. Its README has what each shows
  examples/SDL/          SDL's official examples in C#. Its README has what each shows
  examples/Shared/       What both have in common: the base class of an example, and the game that goes from one to the next
  games/                 Small games for trying out the GameApp SDK and SDL from source: Paddles, Lava for shader hot reload, Diorama for 3D models, and Outpost for user interfaces
  tests/SDL.Tests/       Unit tests for SDL and its source generators, from source: `dotnet test` in src/cs
  tests/SDL.Ttf.Tests/   Unit tests for SDL.Ttf; skipped without the native libraries in lib/
  tests/SDL.UI.Tests/    Unit tests for SDL.UI's placements; SDL.Testing.Tests plays Outpost for the rest
  tests/SDL.Models3D.Gltf.Tests/  Unit tests for SDL.Models3D.Gltf, from source
  tests/SDL.ImGui.Tests/ Unit tests for SDL.ImGui, from source
  tests/SDL.Testing.Tests/  Tests for SDL.Testing, and with it for the games, which they play; skipped without the native library in lib/
  tests/SDL.Testing.Tests.Game/  A game for them that writes down the events it gets, or draws a shader that tests matrices, textures, storage buffers or the fragment stage
  tests/Editor.Tests/  Unit tests for the editor, from source
  tests/ImGui.Tests/     Unit tests for ImGui and its bindings; skipped without the native library in lib/
  tests/Assetyard.Models3D.Blender.Tests/  Unit tests for Assetyard.Models3D.Blender; some need Blender, and are skipped without it
  tests/Assetyard.Tool.Tests/  Unit tests for Assetyard's translation of C# shaders, and for Assetyard.Shaders
  tests/Sdk.Analyzers.Tests/  Unit tests for the SDKs' own code style rules and their fixes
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

Every package carries a copy of `Sdks/Content/` as `content/`, so a project only needs the one package it uses. This repository's own projects use `Microsoft.NET.Sdk` and import the shared files directly through `src/cs/Directory.Build.props`. Its test projects, those named `*.Tests`, also get the settings of `Sdk.Tests`, through `src/cs/tests/Directory.Build.props`.

The SDKs must never put Bottlenose Labs' name on other people's projects: no company, authors, copyright, package ID prefix, icon or file header by default. This repository sets its own identity in `src/cs/Directory.Build.props` and `.editorconfig`, the same way any other organization would. The tests fail if that identity leaks into a consumer project or into a repository created from a template.

## Code style rules

Rules in the build are how we keep code readable, whether a person or an AI tool writes it: both see what's wrong right away. They're warnings on your computer and errors in CI, so build with `CI=true dotnet build` in `src/cs` before you push. AI tools should always build that way. Run `dotnet test` without `CI=true`, which skips the tests that need a GPU. For a new rule, use the first of these that can do it. We don't add analyzers from others, such as StyleCop, to the SDKs:

1. An analyzer that's built into .NET. Turn it on in `Content/CodeAnalysis/CodeAnalysis.globalconfig`, as a `warning`: an `error` there would also be one on people's own computers.
2. Our own, so we have full control. Use the same setting names as JetBrains' tools when they have the same rule, and write a fix so `dotnet format` can change existing code.

Our own rules for all C# code are in `Sdks/Sdk.Analyzers`, with IDs that start with `BLSTYLE`. Similar rules have similar numbers: `BLSTYLE00xx` is for layout, and `BLSTYLE01xx` for documentation. Start a new hundred for a new kind of rule, and never change or reuse a number that was released, because it's in people's `.editorconfig`. Those for shaders are in `Assetyard/Assetyard.Shaders.Analyzers`. When .NET gets a rule that does the same as one of ours, use .NET's and delete ours.

A new rule can break the CI of every project that updates its SDK. Say so in the pull request, with how to fix the code and how to turn the rule off.

This repository's projects use the analyzers from source, through `Sdks/Sdk.Analyzers/FromSource.targets`. Shaders in other repositories don't use the SDKs, so the `Assetyard.Shaders` package has the analyzers too, and Assetyard runs them when it cooks a shader: add a new analyzer to the list in `ShaderSource.cs`.

### JetBrains' formatter

It's optional, and can clean up what the analyzers don't check, such as the indentation of XML documentation. `.editorconfig` has the settings that make it agree with the analyzers, and `bottlenoselabs.Sdk.slnx.DotSettings` has the `Format` profile, which only changes layout. The tool needs 1 GB:

```bash
dotnet tool install --global JetBrains.ReSharper.GlobalTools
cd src/cs
jb cleanupcode bottlenoselabs.Sdk.slnx --profile=Format --include="**/*.cs" --exclude="**/Generated/**"
```

When it changes code that the analyzers accept, look whether the result is better. If it isn't, change its settings, also in the templates' `.editorconfig`.

## Upgrading .NET

For a new major version, such as from .NET 11 to 12. These steps are for people and AI tools alike:

1. Read what's new in [.NET](https://learn.microsoft.com/dotnet/core/whats-new/) and [C#](https://learn.microsoft.com/dotnet/csharp/whats-new/), and all the [breaking changes](https://learn.microsoft.com/dotnet/core/compatibility/breaking-changes), also those of the SDK, MSBuild and NuGet. Read the pages themselves: what an AI tool remembers can be older than the release.
2. List the new analyzers. The .NET SDK has the rules of each version, so compare them, here for 11 and 12:

   ```bash
   config="$(dotnet msbuild src/cs/production/GameEngine/SDL -getProperty:MSBuildSDKsPath)/Microsoft.NET.Sdk/analyzers/build/config"
   diff "$config/analysislevel_11_all.globalconfig" "$config/analysislevel_12_all.globalconfig"
   ```

   That has the `CA` rules. For the `IDE` rules and their options, read the [code style rules](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/style-rules/).
3. For each new rule, decide whether it stays on: `AnalysisMode` is `all`, so new `CA` rules are errors in CI at once. Turn one off in `CodeAnalysis.globalconfig` only with a comment that says why.
4. Check whether a new rule replaces one of [our own](#code-style-rules), and whether the reasons for the rules that are turned off still hold.
5. Look for settings in `Sdks/Content/` that are now .NET's default, and for workarounds that aren't needed anymore. Delete them.
6. Update the version everywhere: `git grep -nE "net11\.0|11\.0\.|\.NET 11"` finds `global.json`, the projects, the bindings' configuration, the workflows and the docs. Some things follow from it:
   - the oldest macOS and Linux that .NET supports: `GameAppMinimumMacOSVersion`, and where CI builds the native libraries;
   - Roslyn in the analyzer projects, which has to be one that the oldest supported compiler loads, and in `Assetyard.Tool`, which compiles shaders with the newest C#.
7. Build, then run the unit tests and [the script below](#testing). Run the games' tests on a computer with a GPU, because CI skips them.
8. In the pull request, list the new rules and what was decided for each, what was deleted, and what breaks for projects that use the SDKs.

For a new feature band or patch, such as 11.0.200, steps 1, 6 and 7 are enough, with its release notes instead.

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

`src/cs/games/Paddles` is a small game: two paddles and a ball. It uses `bottlenoselabs.Sdk.GameApp`, the engine and SDL from source, not from packages, so changes to either show up the next time you run it, without packing:

```bash
ext/build-sdl.sh                          # Once: the native SDL library for this computer, in lib/
dotnet run --project src/cs/games/Paddles
```

The left paddle is W and S; the right is the arrow keys, or the computer until someone presses one. Space serves and Escape quits.

`--frames <count>` lets the computer play both sides for that many frames, then prints the score and quits: CI runs it for 600 frames with `SDL_VIDEODRIVER=dummy`. Add `--screenshot <file.bmp>` to save the last frame.

Its project file imports `production/Sdks/Sdk.GameApp/Sdk/` by path instead of `<Project Sdk="...">`. `games/Directory.Build.props` and `Directory.Build.targets` swap the GameEngine package for project references to what it has and copy the native libraries from `lib/`.

`src/cs/games/Lava` draws one shader over its window with SDL's GPU API, for trying Assetyard and hot reload. The shader is in C#. It needs a GPU, so CI only builds it and cooks its shaders:

```bash
ext/build-shadercross.sh                                                # Once: SDL_shadercross, in lib/
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- watch src/cs/games/Lava
dotnet run --project src/cs/games/Lava                                  # In another terminal; then edit Assets/Raw/Shaders/
```

`src/cs/games/Diorama` draws an animated 3D model made by a C# script, for trying `SDL.Models3D.Gltf` and models' hot reload. It needs a GPU, and [Blender](https://www.blender.org) to cook the model, so CI only builds it and cooks its shader, which is in C#:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- watch src/cs/games/Diorama
dotnet run --project src/cs/games/Diorama                               # In another terminal; then edit Assets/Raw/Models/Diorama.model.cs
```

Drag next to its windows to turn the camera around the model, and scroll to zoom.

It's also for testing other models, and how fast they are. Click **Open...** in its **Diorama** window to choose a `.glb` file from anywhere, drop one on the window, or start with one:

```bash
dotnet run --project src/cs/games/Diorama -- --model ~/Downloads/Dog.glb
```

The **Performance** window has how long frames take, how much memory the game used in the last minute in RAM and on the GPU (only on macOS) and when there were garbage collections, how long the model took to load, and how much there is to it. Turn off **Wait for the screen** to compare models: with it, all that are fast enough take as long as the screen does. For numbers like those of a published game, run it with `--configuration Release -p:IsEnabledImGui=true` after cooking its assets. F1 hides all windows.

Add `--screenshot <file.bmp>` to save one frame and quit, or `--no-hot-reload` to keep the assets it started with.

[`src/cs/examples/SDL.Gpu`](src/cs/examples/SDL.Gpu/README.md) has small examples of SDL's GPU API, such as a triangle, textures and compute shaders. `GpuExamplesTests` in `SDL.Testing.Tests` checks what each of them draws. It needs a GPU, so CI only builds them and cooks their shaders. To add an example, put it in `Examples/` and in the list in `Game.cs`, with its number in SDL_gpu_examples, and add a test and a line in the README. Each has to be easy to read from top to bottom, because people copy from them.

[`src/cs/examples/SDL`](src/cs/examples/SDL/README.md) has SDL's official examples in C#, such as drawing in 2D, gamepads, sound, and a few small games. What they show is the same as in C, because people compare them, but the code uses the engine's types instead of SDL's functions. If one is missing, add it to the engine. `SdlExamplesTests` checks what each of them draws or plays, also in CI. Two sounds have licenses of their own, so they're copied from the `ext/SDL` submodule when it builds, and aren't in this repository. To add an example, put it in the folder of its category and in the list in `Game.cs`, with its number in SDL's `examples/`, and add a test and a line in the README.

## SDL

SDL's C source is in the `ext/SDL` submodule, pinned to an SDL release. You only need it to build the native library; clone it with:

```bash
git submodule update --init --depth 1 ext/SDL
```

Build the native library for your computer with `ext/build-sdl.sh`. It writes `lib/<runtime identifier>/SDL/` (for example `lib/osx-arm64/SDL/libSDL3.dylib`), which `SDL.Native` packs as `runtimes/<runtime identifier>/native/`. Platforms you haven't built are left out of a local package. You need CMake and a C compiler; on Linux, also [SDL's development packages](https://wiki.libsdl.org/SDL3/README-linux).

In CI, `.github/workflows/native-library.yml` builds all six platforms of SDL, of [SDL_ttf](#sdl_ttf), of [ImGui](#imgui) and of [msdf-atlas-gen](#msdf-atlas-gen), each only when its inputs change: the submodule's commit and the files it's built with. A finished build comes from the store (below), then an Actions cache, and only then a build. Both are read and written on Linux, so a stored or cached platform doesn't wait for a Windows or macOS runner. Each build is an artifact named after its folder and runtime identifier, such as `SDL_ttf-native-linux-x64`, and jobs that need one download it and put it back in its folder with `ext/native-artifacts.sh`.

Every game references `bottlenoselabs.GameEngine`, which brings SDL, and the test game also uses SDL_ttf, so `src/cs/tests/Consumers/test.sh` needs your computer's SDL, SDL_ttf and ImGui libraries in `lib/`: run `ext/build-sdl.sh`, `ext/build-ttf.sh` and `ext/build-imgui.sh` once first. The test games run SDL with its dummy video driver, so no window opens.

The C# bindings in `src/cs/production/GameEngine/SDL/Interop/Generated/` are generated from the same headers by `bindgen/SDL/bindgen.sh`: `extract` reads SDL's C API with clang for each platform (c2ffi), `merge` combines them, and `generate` writes the C# code (c2cs). Each operating system can only extract its own platforms, so `.github/workflows/sdl-bindgen.yml` does it on Windows, macOS and Linux whenever the bindgen setup or the SDL submodule changes. It fails if the committed bindings differ from what it generates, and uploads the generated files as the `sdl-bindings` artifact; commit those. Don't edit `Generated/` by hand. `config-extract.json` has the headers and names that are left out. The bindings are the static class `bottlenoselabs.SDL.Interop` (callers use `using static bottlenoselabs.SDL.Interop;`), and c2cs's runtime helpers such as `CBool` and `CString` are in the namespace `bottlenoselabs.SDL.Runtime`.

To upgrade SDL, check out a newer release tag in the submodule, then commit it together with the regenerated bindings from the `sdl-bindings` artifact:

```bash
git -C ext/SDL fetch --depth 1 origin tag release-<version>
git -C ext/SDL checkout release-<version>
git add ext/SDL
```

## SDL_ttf

[SDL_ttf](https://github.com/libsdl-org/SDL_ttf) draws text with fonts. Its source is in the `ext/SDL_ttf` submodule, which has submodules for the libraries in it: FreeType, HarfBuzz, PlutoSVG and PlutoVG. Build the native library, which also needs SDL's source to link to, then run the tests:

```bash
git submodule update --init --depth 1 ext/SDL
git submodule update --init --recursive --depth 1 ext/SDL_ttf
ext/build-sdl.sh
ext/build-ttf.sh      # On Linux, also needs patchelf
cd src/cs && dotnet test --project tests/SDL.Ttf.Tests
```

The library loads the SDL next to it, by the name `ext/build-sdl.sh` gives it: see [Native libraries](#native-libraries). It has the C++ runtime that HarfBuzz needs inside it on Windows and Linux, because players may not have it. The licenses of everything in it are next to it in `lib/<runtime identifier>/SDL_ttf/licenses/`, and `SDL.Ttf` packs both.

`bindgen/SDL_ttf/bindgen.sh` generates the bindings in `src/cs/production/GameEngine/SDL.Ttf/Interop/Generated/` with the same steps as SDL's, and `.github/workflows/ttf-bindgen.yml` checks them on each platform. They leave out SDL's own types and use those of `bottlenoselabs.SDL`.

### Text with the GPU

`SDL.Ttf` also draws text with SDL's GPU API, from fonts that Assetyard cooks (see [Assetyard](#assetyard)). `GpuFont` loads a cooked font: the font for SDL_ttf, opened at 1024 pixels per em, and its atlas on the GPU. `GpuText` is a `TTF_Text` without a text engine: SDL_ttf still lays it out, with HarfBuzz, and `TextLayout` reads where it put each glyph from the text's draw operations. Those are in `SDL_textengine.h`, which the bindings leave out, because c2ffi takes its structs from `SDL_ttf.h`, which only names them: `Interop/TextData.cs` has the fields it reads, with their offsets. A draw operation has where SDL_ttf would copy the glyph's bitmap, so `TextLayout` takes the glyph's bitmap offset away to find where the glyph is on the baseline, and puts the atlas's glyph there. SDL_ttf only gives that offset by character, so cooked fonts have a character for each glyph. `TextLayoutTests` in `SDL.Ttf.Tests` checks this without a GPU, and `TextTests` in `SDL.Testing.Tests` compares the test game's text with how SDL_ttf draws it.

`TextRenderer` draws texts with its own shader, in C#, which is cooked and committed like `SDL.ImGui`'s (see [ImGui](#imgui)). After changing it in `Assets/Raw`, or `TextUniforms.cs`, which it includes, cook it again:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/production/GameEngine/SDL.Ttf
```

### Game UI

`SDL.UI` draws user interfaces for games with the GPU: `GameUI` lays out what a frame describes, and draws it with its own shader, in C#, and `TextRenderer`. Each box is two triangles a little bigger than it, for its glow and its smooth edge, and the shader draws its shape as a distance from its edge, in the panel's units, so it's sharp at any size and angle, as texts are. Lines are boxes turned along them. A panel's boxes are drawn in batches, one for each image in a row, with a white texture for boxes without one, then its texts over them.

Layout keeps what's drawn in lists, and a container that ends moves what's in it, such as to the middle of a grid's cell, so nothing is measured twice. Events come between frames, so the mouse and the focus find buttons where the last frame put them. On a panel in the world, the mouse is a ray from the camera, through the inverse of the panel's transform and the camera's view and projection, which crosses the panel where its z is 0. Nothing in a frame makes garbage: `OutpostTests` in `SDL.Testing.Tests` checks it, with the rest of what Outpost shows, and `UIShaderTests` checks the shader on the CPU.

The shader is cooked and committed like `SDL.Ttf`'s. After changing it in `Assets/Raw`, or `UIUniforms.cs`, which it includes, cook it again:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/production/GameEngine/SDL.UI
```

To upgrade SDL_ttf, check out a newer release tag in the submodule, as for SDL, and commit it with the regenerated bindings from the `ttf-bindings` artifact. Check that `SDL_textengine.h` has the same fields as `Interop/TextData.cs`. If it has other libraries in it, add their licenses to `ext/build-ttf.sh`, the checks in `main.yml`, and [Licenses](docs/licenses.md).

## Native libraries

The scripts in `ext/` build each native library and tool into a folder of its own, `lib/<runtime identifier>/<name>/`, named after its submodule in `ext/`: `SDL`, `SDL_ttf`, `imgui`, `SDL_shadercross` and `msdf-atlas-gen`. The licenses of what's in one are in its `licenses/` folder. A package or a test picks the files it needs from those folders; in a game's folder, the libraries are next to each other.

They build each native library from its source, then change a few names inside it, so that it works in a game's folder and not only on the computer that built it:

- **Its own name**, by which other libraries load it: the file's name, such as `libSDL3.dylib`, without a version number. SDL's on Linux keeps its number, which works, as the table below explains.
- **The names of the libraries it needs.** SDL_ttf and SDL_shadercross need SDL, and have to ask for it by the name that `bottlenoselabs.SDL.Native` gives it, so that a game has only one SDL.
- **Where it looks for them**: in its own folder, never in the folders of the computer that built it.

Each operating system has its own format, and its own tools to read and change these names:

| | Windows (PE, `.dll`) | macOS (Mach-O, `.dylib`) | Linux (ELF, `.so`) |
| --- | --- | --- | --- |
| Its own name | The file's name | The install name: `@rpath/libSDL3.dylib` | `SONAME`: `libSDL3_ttf.so` |
| The libraries it needs | `SDL3.dll` | `@rpath/libSDL3.dylib` | `NEEDED`: `libSDL3.so` |
| Where it looks | Its own folder, when it's loaded by its full path, as .NET does | `LC_RPATH`: `@loader_path` | `RUNPATH`: `$ORIGIN` |
| Read them | `dumpbin /dependents`, from Visual Studio | `otool -L` (names), `otool -l` (where) | `readelf -d` |
| Change them | Nothing to change | `install_name_tool`, then `codesign`, because changing a library breaks its signature and macOS won't load it | `patchelf` |
| See what loads while it runs | Process Monitor | `DYLD_PRINT_LIBRARIES=1` | `LD_DEBUG=libs` |

What each script changes:

| Script | macOS | Linux |
| --- | --- | --- |
| `build-sdl.sh` | Copies `libSDL3.0.dylib` as `libSDL3.dylib`, and makes that its own name | Copies `libSDL3.so.0.<version>` as `libSDL3.so`. Its own name stays `libSDL3.so.0`; the others ask for SDL as `libSDL3.so`, and Linux finds that file next to them |
| `build-ttf.sh` | Its own name, SDL's name, and `@loader_path` | Its own name, SDL's name, and `$ORIGIN`, then checks them with `readelf` |
| `build-shadercross.sh` | The same for the tool and every library next to it | The same for the tool and every library next to it |
| `build-imgui.sh` | Nothing: it needs no other library | Nothing |
| `build-msdf.sh` | Nothing: it's one file, with FreeType inside it | Nothing |

Ubuntu 22.04's `patchelf`, which CI builds Linux with, once mixed up the names when one run changed a library's own name, a needed library's name and where it looks, all at once. So `build-ttf.sh` makes one change per run, and fails if the names aren't right afterwards.

A library also must not need what players may not have. On Linux, that's a newer glibc than Ubuntu 22.04's, which `native-library.yml` checks for SDL, SDL_ttf, ImGui and msdf-atlas-gen. SDL_ttf and msdf-atlas-gen have C++ in them, so `build-ttf.sh` and `build-msdf.sh` also check that they don't need the C++ runtime on Linux, or the Visual C++ runtime on Windows.

To check a library from CI on a Mac, download its artifact from the run: `gh run download <run> --name SDL_ttf-native-linux-x64`. LLVM's tools read all three formats: `brew install llvm`, then `$(brew --prefix llvm)/bin/llvm-readelf -d` for Linux and `$(brew --prefix llvm)/bin/llvm-readobj --coff-imports` for Windows. `otool` reads macOS's.

## Running games without a window

To try a game without a window in front of what you're doing, such as from a script, set `BOTTLENOSELABS_DNAENGINE_HIDDEN=1`, or `ApplicationOptions.IsHidden` in code. The game updates and draws as usual, but never shows a window or comes to the front. It still needs a GPU:

```bash
BOTTLENOSELABS_DNAENGINE_HIDDEN=1 dotnet run --project src/cs/games/Diorama   # Runs until Ctrl+C
dotnet run --project src/cs/games/Diorama -- --screenshot diorama.bmp   # Always hidden; saves one frame and quits
```

## The engine

`src/cs/production/GameEngine/Engine` is the `bottlenoselabs.GameEngine` package. It has no code: it packs the assemblies of other projects, listed in `Engine.props`, which are always released together. They stay separate projects so each only uses what it should: `ImGui` doesn't know SDL, for example. To add one, add it to `Engine.props`, and to the check in `main.yml`.

SDL is a package of its own, for apps that don't need the rest.

## Testing games

[Testing games](docs/testing-games.md) explains `src/cs/production/GameEngine/SDL.Testing`, and how to write tests that always go the same way. This repository's are in `tests/SDL.Testing.Tests`; `PaddlesTests` and `DioramaTests` are examples. A script outside of `src/cs` can use it from source:

```csharp
#:project /path/to/sdk/src/cs/production/GameEngine/SDL.Testing/SDL.Testing.csproj
using bottlenoselabs.SDL.Testing;

using var game = GameDriver.StartProject("/path/to/sdk/src/cs/games/Paddles");
game.Step(60);
Console.WriteLine(game.SendCommand("score"));
```

Games with SDL's GPU API need a GPU, so those tests are skipped in CI. The others run there with SDL's dummy video driver, as here:

```bash
cd src/cs
dotnet test --project tests/SDL.Testing.Tests
SDL_VIDEODRIVER=dummy dotnet test --project tests/SDL.Testing.Tests     # As in CI, without a GPU
```

The test and the game talk over a named pipe, whose name is in the environment variable `BOTTLENOSELABS_DNAENGINE_TEST_PIPE`. The game's side is `src/cs/production/GameEngine/SDL/Testing`. When the commands change, change `TestProtocol.Version`.

## ImGui

[Dear ImGui](https://github.com/ocornut/imgui) is in the `ext/imgui` submodule. It's C++, which C# can't call, so `ext/dcimgui` has a C API for it, copied from a [dear_bindings](https://github.com/dearimgui/dear_bindings) release. Build both as one native library, then run the tests:

```bash
git submodule update --init --depth 1 ext/imgui
ext/build-imgui.sh
cd src/cs && dotnet test --project tests/ImGui.Tests
```

`bindgen/ImGui/bindgen.sh` generates the bindings in `src/cs/production/GameEngine/ImGui/Interop/Generated/` with the same steps as SDL's, and `.github/workflows/imgui-bindgen.yml` checks them on each platform. It leaves out the functions with a C format string, such as `ImGui_Text`, because C# can't pass variable arguments to them safely. Use the ones that take plain text, such as `ImGui_TextUnformatted`.

`src/cs/production/GameEngine/ImGui` has those bindings, and `Gui`: controls that take C# strings and `ref` values instead of pointers. Add controls there as tools need them. It doesn't know SDL.

`src/cs/production/GameEngine/SDL.ImGui` is only for what needs both: it gives ImGui SDL's input, opens its windows, and draws it with SDL's GPU API. [Game tools](docs/game-tools.md) explains how games use it.

The native library is in the GameEngine package for all six platforms. `buildTransitive/bottlenoselabs.GameEngine.targets` in that project leaves it out of Release builds.

Its shader is in C#. Assetyard cooks it, and the cooked file is committed, so it's part of the assembly. After changing it in `Assets/Raw`, or `ImGuiUniforms.cs`, which it includes, cook it again:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/production/GameEngine/SDL.ImGui
```

CI cooks it again on Linux, and fails when the result isn't what's committed. macOS and Linux write the same bytes. Windows has another build of the shader compiler, so if CI fails after cooking there, cook on one of the others. Also cook again after upgrading SDL_shadercross.

To upgrade ImGui, check out a newer `-docking` tag in the submodule, copy `dcimgui.h` and `dcimgui.cpp` from the dear_bindings release for that version, and update the versions in `ext/dcimgui/README.md` and `ImGui.Tests`. Commit it all together with the regenerated bindings.

## Editor

`src/cs/production/GameEngine/Editor` shows tools for making a game over it, with `SDL.ImGui`. [Game tools](docs/game-tools.md#the-editor) explains what they do and how games use them. Diorama does; F1 shows and hides them.

In Debug, it runs `assetyard watch --json` for the game's project, in a process of its own, and reads a line of JSON for each thing that happens. Those lines are `LogEvent` in Assetyard and `AssetyardEvent` in the editor: change them together. Assetyard stops when its input is closed, so it doesn't outlive a game that crashes.

The model viewer's shader is in C#. It's a copy of Diorama's, so that changing the light in Diorama doesn't change the editor: fix a bug in both. It's cooked, committed and checked by CI like `SDL.ImGui`'s. After changing it in `Assets/Raw`, or `ModelUniforms.cs`, which it includes, cook it again:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/production/GameEngine/Editor
```

## Assetyard

`src/cs/production/Assetyard/Assetyard.Tool` is a .NET tool that cooks a game's assets, from `Assets/Raw` into `Assets/Cooked` with the same folders and names: `assetyard cook` once, or `assetyard watch` while the game runs. It compiles shaders with SDL_shadercross (see below), and cooks models by running `Blender/cook_model.py` in the computer's Blender, which isn't in the packages. A C# model script runs first: `Model.Save` writes the model as JSON, and `Blender/model.py` makes it in Blender. When that JSON changes, change `Format` in `Model.cs`, `FORMAT` in `model.py`, and the check in `test.sh`. Files with nothing to cook are copied as they are.

Cooked fonts are `.font` files, from `.ttf` and `.otf` files: the font, for SDL_ttf to lay text out, and an atlas of its glyphs as multi-channel signed distance fields (MSDF), drawn by [msdf-atlas-gen](#msdf-atlas-gen). `FontFile.cs` in `bottlenoselabs.SDL.Ttf` has their format, and Assetyard compiles the same file, as for shaders: change `Version` in it when the format changes. The atlas has glyphs by their numbers in the font, which is what SDL_ttf lays text out with, so `CharacterMap.cs` reads which glyph each character is, and the file has a character for each glyph, for SDL_ttf to give its size by. Each glyph is drawn twice, in one image: with sharp corners in red, green and blue, and as a plain distance in alpha. Where they disagree by more than a pixel, between the pixels where a GPU blends them, the glyph has outlines that overlap, and the sharp one has flaws there: `FontCooker` then copies alpha into the other three channels for that glyph. The plain distance changes as fast as the one SDL_ttf draws with `TTF_SetFontSDF`, so a game can draw glyphs that aren't in the atlas with SDL_ttf and the same shader.

Cooked shaders are `.shader` files. `ShaderFile.cs` in `bottlenoselabs.SDL` has their format, and Assetyard compiles the same file, so one can't change without the other. When the format changes, change `Version` in it, and cook the committed shaders of `SDL.ImGui`, `SDL.Ttf`, `SDL.UI` and `Editor` again. `assetyard extract` writes what's in one to files.

Shaders in C# are an experiment. `ShaderSource` compiles one with Roslyn, against the .NET that runs Assetyard and `Assetyard.Shaders`, so no project is built, and it's as fast to cook as HLSL. `ShaderTranslator` then writes HLSL from the compiler's operations, not its syntax, so conversions and overloads are already resolved. Anything that it doesn't know is an error, never a guess. It's in `Assetyard.Shaders.Analyzers`, because `ShaderAnalyzer` runs it too: editors show the errors of the translation itself, not of a copy of its checks. Assetyard runs the analyzer before it cooks, with the `.editorconfig` files that apply to the shader. Errors are for shaders that can't be cooked, and warnings for code that's hard to read (`ShaderReadability`). To add a function, add it to `Shader.cs` with `[Hlsl("...")]`, and with C# that gives the same result, for running shaders in tests. To see the HLSL of a shader, use `assetyard extract Lava.shader.cs`. Matrices have the same rows in HLSL as in .NET, and `A * B` is `mul(A, B)`. `MatrixTests` in `SDL.Testing.Tests` compares what the GPU makes of `Matrices.shader.cs` with the same code on the CPU: add what a shader can do with matrices there too. `TextureTests` does the same for `Textures.shader.cs`, with each kind of sampler, and for `ComputeTextures.shader.cs`, which writes textures for it, and `StorageTests` for `Storage.shader.cs`, and for `Compute.shader.cs`, which writes what that one shows. Storage buffers are a `ByteAddressBuffer` in HLSL, with a function that reads each field from where C# has it: a `StructuredBuffer` would have padding that C# doesn't.

Assetyard's README explains how games use it.

It's packed as one package per platform, plus a small one that points to them, so `dotnet tool install` downloads only the user's platform. Each platform package carries that platform's SDL_shadercross and msdf-atlas-gen from `lib/<runtime identifier>/`, in `shadercross/` and `msdf-atlas-gen/` next to the tool. The packages are framework-dependent, so all six pack on any computer: a local pack only has the tools for the platforms in `lib/`, and releases set `RequireShaderCrossTools` and `RequireMsdfAtlasGenTools` to fail unless every package has its own.

To try it from source, build it and run `dotnet artifacts/bin/Assetyard.Tool/debug/Assetyard.dll cook <folder>`. To try it as users install it, pack it and run `src/cs/tests/Assetyard/test.sh`, which CI also runs for Linux x64. CI has no Blender, so it only runs the model scripts, and skips cooking them: run the script on a computer with Blender after changing that.

```bash
ext/build-shadercross.sh                          # Once: SDL_shadercross for this computer, in lib/<runtime identifier>/SDL_shadercross/
ext/build-msdf.sh                                 # Once: msdf-atlas-gen for this computer, in lib/<runtime identifier>/msdf-atlas-gen/
dotnet pack src/cs/production/Assetyard/Assetyard.Tool
dotnet pack src/cs/production/Assetyard/Assetyard.Models3D.Blender
dotnet pack src/cs/production/Assetyard/Assetyard.Shaders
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

[SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross) compiles HLSL shaders to the formats SDL's GPU API needs: SPIR-V (Vulkan), MSL (Metal) and DXIL (Direct3D 12). It also writes the resource counts SDL needs to create a shader, as JSON. Assetyard puts them all in one file. It's in the `ext/SDL_shadercross` submodule, pinned to a commit, because it has no releases.

Build its command line tool for your computer with `ext/build-shadercross.sh`, and check it with `ext/test-shadercross.sh`. It writes `lib/<runtime identifier>/SDL_shadercross/`: the tool and the libraries it loads, set up to find each other in that folder, with SDL's own copy. An Intel Mac build on an Apple Silicon Mac needs Rosetta: DXC builds tools that it runs to build itself. You need CMake and a C/C++ compiler; on Linux, also patchelf. The script prints the submodule commands it needs.

The slow part is DirectXShaderCompiler (DXC), which it uses for HLSL. On Windows the script downloads Microsoft's prebuilt DXC. On macOS and Linux it builds DXC from source: more than 10 minutes on a fast computer, and much longer on a CI runner. Microsoft publishes no DXC for macOS or Linux Arm64, and its Linux x64 build needs glibc 2.38, newer than the Ubuntu 22.04 that CI builds Linux on so the tool also runs on older distributions.

The same folder is also packed as `bottlenoselabs.SDL.ShaderCross.Native`, for apps that compile shaders while they run: the libraries, without the tool or SDL, in `runtimes/<rid>/native/`. It depends on `bottlenoselabs.SDL.Native`, and uses the same runtime identifiers, so in an app's output SDL_shadercross finds SDL next to itself and there's one SDL. For that, `ext/build-shadercross.sh` names the libraries as .NET and SDL.Native do: `libSDL3.dylib` and `libSDL3_shadercross.dylib`, not `libSDL3.0.dylib`, and `libSDL3.so`, not `libSDL3.so.0`. To try it, pack `SDL.Native` and `SDL.ShaderCross.Native`, then run `src/cs/tests/ShaderCrossNative/test.sh`.

In CI, `.github/workflows/shadercross-native.yml` builds all six platforms, each only when its inputs change: the SDL_shadercross commit and the build script, but not SDL's commit, so updating SDL doesn't build DXC again. Like SDL, a finished build comes from the store, then an Actions cache, and only then a build; each one that passes is saved, even when another platform fails. Each macOS build takes about 40 minutes, so it's worth not repeating. It has its own workflow, and not `native-library.yml`'s, because it clones other submodules on Windows than elsewhere, takes longer, and runs `ext/test-shadercross.sh`.

### The store of native builds

Actions caches are deleted after 7 days unused, and a branch can't read another branch's caches, except the default branch's. So CI also keeps every finished native build as an asset of one GitHub release in this repository, `native-builds`: one `.tar.gz` per platform, named after a hash of its inputs, with `ext/native-store.sh`. Release assets never expire and every branch can read them, so a build is only repeated when its inputs change, and the macOS runners, which are scarce, are only needed then.

Only runs on the default branch write to the store, including builds they found only in a cache. Pull requests only read it, so code that wasn't reviewed never puts binaries there. The `native-builds` release isn't a release of this repository; it's marked as a pre-release.

SDL_shadercross has the same policy as SDL: no generative AI in contributions to it. Don't change `ext/SDL_shadercross`, and don't send it changes made with AI tools.

## msdf-atlas-gen

[msdf-atlas-gen](https://github.com/Chlumsky/msdf-atlas-gen) draws a font's glyphs as multi-channel signed distance fields, with [msdfgen](https://github.com/Chlumsky/msdfgen), into one atlas image. Assetyard runs it to cook fonts; games don't have it, only what it cooked. Its source is in the `ext/msdf-atlas-gen` submodule, pinned to a release, with msdfgen as its own submodule. It reads fonts with FreeType, from the `ext/SDL_ttf` submodule. Build it for your computer:

```bash
git submodule update --init --depth 1 ext/msdf-atlas-gen ext/SDL_ttf
git -C ext/msdf-atlas-gen submodule update --init --depth 1 msdfgen
git -C ext/SDL_ttf submodule update --init --depth 1 external/freetype
ext/build-msdf.sh
```

It writes `lib/<runtime identifier>/msdf-atlas-gen/`: the tool, with FreeType inside it, and on Windows and Linux the C++ runtime too, and the licenses of what's in it. It's built without vcpkg, Skia, libpng and Artery Font, which it doesn't need for Assetyard. Without Skia, it can't merge overlapping outlines first, which is why Assetyard looks for flaws in what it draws ([Assetyard](#assetyard)). v1.4 only compiles with Clang as C++17. In CI, `native-library.yml` builds it like SDL_ttf, and doesn't build it again when only SDL_ttf changes: it keeps the FreeType it was built with.

To upgrade it, check out a newer release tag in the submodule, update its msdfgen submodule, and run `ext/build-msdf.sh`, then the tests that cook fonts: `src/cs/tests/Assetyard.Tool.Tests` and `src/cs/tests/Assetyard/test.sh`. If its JSON or its RGBA image changed, change `FontCooker.cs`.

## Releasing

Releases are published to NuGet.org by the **Release** workflow (`release.yml`), run by hand from the Actions tab on `main`. It uses NuGet trusted publishing; the policy on NuGet.org names `release.yml`. It doesn't build or test again: it checks that the **Main** workflow passed for the same commit on `main`, and packs with the native libraries from that run. Wait for Main to pass before you release. It packs the SDKs, the engine, SDL and the templates with one version (by default the next one of this month, for example `26.12.0`: the year, the month, and a number that starts at 0), pushes them to NuGet.org, and creates a GitHub release with the tag `v<version>`. Other repositories pin the reusable workflows to that tag.

Each package has the license texts of what's in it, and CI checks that. When you add code from others to a package, add its license text to the package and to [docs/licenses.md](docs/licenses.md), and its SPDX name to `PackageLicenseExpression` if it's a different one.
