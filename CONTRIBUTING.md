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
  bc7enc_rdo/            bc7enc_rdo's source, a Git submodule pinned to a commit: Assetyard's texture compressor
  bc7enc/                The CMake file that its tool, bc7enc, is built with, in place of bc7enc_rdo's own
  build-bc7enc.sh        Builds the bc7enc tool into lib/<runtime identifier>/bc7enc/
  meshoptimizer/         meshoptimizer's source, a Git submodule pinned to a release: Assetyard's mesh optimizer
  build-meshoptimizer.sh Builds the meshoptimizer library into lib/<runtime identifier>/meshoptimizer/
  cldr/                  CLDR's plural rules, copied from cldr-json: Assetyard cooks them into games' texts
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
        Game/              Game settings and platform packaging (used by Sdk.Game only)
        Publish/           Publish settings (used by Sdk.Game, Sdk.WebApi and Sdk.Tool)
        Tests/             xUnit and settings for tests (used by Sdk.Tests, and by this repository's own tests)
        Tool/              Settings for command line tools (used by Sdk.Tool only)
        WebApp/            Blazor WebAssembly and MudBlazor (used by Sdk.WebApp only)
        NuGet/             Package defaults
      Sdk.Library/Sdk/     The entry points MSBuild imports for bottlenoselabs.Sdk.Library
      Sdk.Tool/Sdk/        The entry points for bottlenoselabs.Sdk.Tool
      Sdk.Tests/Sdk/       The entry points for bottlenoselabs.Sdk.Tests
      Sdk.WebApi/Sdk/      The entry points for bottlenoselabs.Sdk.WebApi
      Sdk.WebApp/Sdk/      The entry points for bottlenoselabs.Sdk.WebApp
      Sdk.Game/            bottlenoselabs.Sdk.Game: its entry points, Sdk.props and Sdk.targets, packed as Sdk/
        Dna/Framework/     bottlenoselabs.Sdk.Game.Dna.Framework, DNA Framework: what every game is built on: memory, UTF-8 text, results and checks, one type to a file, in a namespace for each folder. Every game references it
        Dna/Generators/    Sdk.Game.Dna.Framework.Generators: the source generator for memory call sites. In the Sdk.Game.Dna.Framework package, so it matches the framework it writes code for
        Analyzers/         The game code rules, in the Sdk.Game package: a folder for each rule, BLGAME0001/ to BLGAME0012/, with its analyzer. What several rules share is at the top
      Sdk.Analyzers/       Our own code style rules. In every SDK package
      Sdk.Analyzers.CodeFixes/  Their fixes, for editors and `dotnet format`. In every SDK package
      SdkPackage.targets   How the SDK packages are packed
      Templates/           bottlenoselabs.Templates: the bl-game, bl-webapp and bl-lib templates
    Bindings/            C# bindings for C libraries, 1:1 with their C APIs, generated by bindgen into each Interop/Generated/
      Runtime/             The types that every library of bindings shares, such as CString and CBool; compiled into SDL's
      SDL/                 bottlenoselabs.SDL: SDL's bindings ("unsafe" API)
      SDL.Native/          bottlenoselabs.SDL.Native: the native SDL library for every platform
      SDL.Ttf/             bottlenoselabs.SDL.Ttf: SDL_ttf's bindings, with its native library
      SDL.ShaderCross.Native/  bottlenoselabs.SDL.ShaderCross.Native: the native SDL_shadercross library for every platform
      ImGui/               bottlenoselabs.ImGui: Dear ImGui for C#: Gui has controls, and Interop the bindings. In the DnaEngine package
    DnaEngine/           DNA Engine, what games are made of, built on the bindings
      DnaEngine/           Windows, input, audio, 2D rendering, the GPU, assets, jobs and entities ("safe" API)
      DnaEngine.Text/      Text drawn with the GPU, from fonts that Assetyard cooks, laid out by SDL_ttf
      DnaEngine.UI/        User interfaces for games, such as menus and HUDs, on the screen or in a 3D world, and the developer menu
      DnaEngine.ImGui/     Shows ImGui over a game, for development tools
      DnaEngine.Models3D.Gltf/  Loads 3D models from .glb files and draws them, with the engine's public API only
      DnaEngine.Testing/   Runs a game from a test or a script, with input and screenshots
      DnaEngine.SourceGenerators/  Source generators that the package carries as analyzers: [GpuVertex], [DeveloperCommand], [GameCommand], and a game's Texts
      DnaEngine.Editor/    bottlenoselabs.DnaEngine.Editor: tools for making a game, shown over it while it runs
      Package/             bottlenoselabs.DnaEngine: the package with the assemblies of the projects above, except the editor, and ImGui's native library. It depends on bottlenoselabs.Sdk.Game.Dna.Framework
    Assetyard/           Cooks a game's assets, such as shaders and models
      Assetyard.Tool/      bottlenoselabs.Assetyard: the .NET tool, which is the assetyard command
      Assetyard.Models3D.Blender/  bottlenoselabs.Assetyard.Models3D.Blender: the library C# model scripts use; Generated/ is written by bindgen
      Assetyard.Shaders/   bottlenoselabs.Assetyard.Shaders: the library shaders in C# use
      Assetyard.Shaders.Analyzers/  The analyzer for those shaders, and their translation to HLSL. In the Assetyard.Shaders package
  examples/SDL.Gpu/      Small examples of SDL's GPU API, with their shaders in C#. Its README has what each shows
  examples/SDL/          SDL's official examples in C#. Its README has what each shows
  examples/Shared/       What both have in common: the base class of an example, and the game that goes from one to the next
  games/                 Small games for trying out the Game SDK and the engine from source: Paddles, Fireworks for entities, Metropolis for up to a million of them, Lava for shader hot reload, Diorama for 3D models, and Outpost for user interfaces and the developer menu
  tests/DnaEngine.Tests/  Unit tests for the engine's core and its source generators, from source: `dotnet test` in src/cs
  tests/DnaEngine.Text.Tests/  Unit tests for the engine's text layout; skipped without the native libraries in lib/
  tests/DnaEngine.UI.Tests/  Unit tests for DnaEngine.UI's placements; DnaEngine.Testing.Tests plays Outpost for the rest
  tests/DnaEngine.Models3D.Gltf.Tests/  Unit tests for DnaEngine.Models3D.Gltf, from source
  tests/DnaEngine.ImGui.Tests/  Unit tests for DnaEngine.ImGui, from source
  tests/DnaEngine.Testing.Tests/  Tests for DnaEngine.Testing, and with it for the games, which they play; skipped without the native library in lib/
  tests/DnaEngine.Testing.Tests.Game/  A game for them that writes down the events it gets, or draws a shader that tests matrices, textures, storage buffers or the fragment stage
  tests/DnaEngine.Editor.Tests/  Unit tests for the editor, from source
  tests/SDL.Tests/       Unit tests for SDL's bindings; skipped without the native library in lib/
  tests/SDL.Ttf.Tests/   Unit tests for SDL_ttf's bindings; skipped without the native libraries in lib/
  tests/ImGui.Tests/     Unit tests for ImGui and its bindings; skipped without the native library in lib/
  tests/Assetyard.Models3D.Blender.Tests/  Unit tests for Assetyard.Models3D.Blender; some need Blender, and are skipped without it
  tests/Assetyard.Tool.Tests/  Unit tests for Assetyard's translation of C# shaders, and for Assetyard.Shaders
  tests/Sdk.Analyzers.Tests/  Unit tests for the SDKs' own code style rules and their fixes
  tests/Sdk.Game.Analyzers.Tests/  Unit tests for the game code rules: a folder for each rule, and tests of all of them together at the top
  tests/Sdk.Game.Dna.Framework.Generators.Tests/  Unit tests for the memory call site generator
  tests/Consumers/       Test projects that use the packed SDKs, and test.sh
  tests/Assetyard/       Raw assets for Assetyard to cook, and test.sh, which installs the packed tool and runs it
  tests/ShaderCrossNative/  An app that compiles a shader with the packed SDL.ShaderCross.Native, and test.sh
  tests/Packages/        check.sh, which checks that the packages have what a release needs
docs/                    Documentation
```

## How the SDKs work

Each package is an [MSBuild project SDK](https://learn.microsoft.com/visualstudio/msbuild/how-to-use-project-sdk). When a project says `<Project Sdk="bottlenoselabs.Sdk.Game">`, MSBuild finds the package version in `global.json`, downloads it from NuGet, and imports its `Sdk/Sdk.props` before the project file and its `Sdk/Sdk.targets` after it.

Our entry points wrap a Microsoft SDK and add our files around it:

```mermaid
flowchart TB
    subgraph props ["Sdk/Sdk.props: before the project file"]
        A["content/Sdk.props<br/>shared settings"] --> B["content/Game/Game.props<br/>(Game only)"]
        B --> C["Microsoft.NET.Sdk props"]
    end
    C --> P["Your .csproj"]
    P --> D
    subgraph targets ["Sdk/Sdk.targets: after the project file"]
        D["content/Game/Game.Early.targets<br/>(Game only)"] --> D2["content/Publish/Publish.Early.targets<br/>(Game, WebApi and Tool)"]
        D2 --> E["content/Compilation/Compilation.targets"]
        E --> F["Microsoft.NET.Sdk targets"]
        F --> G["content/Sdk.targets"]
        G --> H["content/Game/Game.targets<br/>(Game only)"]
    end
```

Where a setting goes depends on what it needs:

| Put it in | When the setting | Example |
| --- | --- | --- |
| `*.props` | Is a plain default the project can override | `Nullable`, `InvariantGlobalization` |
| `Compilation.targets`, `Game.Early.targets`, `Publish.Early.targets` | Depends on the project file (`OutputType`, `Configuration`), and Microsoft's targets must see it | `PublishAot` for executables in Release |
| `Sdk.targets`, `Game.targets` | Needs everything Microsoft's targets computed, or adds targets and items | Copying assets, packaging after publish |

In the early targets, only set a property when it's empty (`Condition=" '$(PublishAot)' == '' "`), so the project's own value still wins.

Every package carries a copy of `Sdks/Content/` as `content/`, so a project only needs the one package it uses. This repository's own projects use `Microsoft.NET.Sdk` and import the shared files directly through `src/cs/Directory.Build.props`. Its test projects, those named `*.Tests`, also get the settings of `Sdk.Tests`, through `src/cs/tests/Directory.Build.props`.

The SDKs must never put Bottlenose Labs' name on other people's projects: no company, authors, copyright, package ID prefix, icon or file header by default. This repository sets its own identity in `src/cs/Directory.Build.props` and `.editorconfig`, the same way any other organization would. The tests fail if that identity leaks into a consumer project or into a repository created from a template.

## Code style rules

Code has no comments, not even XML documentation: the code says what it does, and an AI tool can explain it to whoever asks. A comment isn't code, so nothing checks it, and it can be wrong or mislead. Name things for what they are instead, and say why in the pull request. The exceptions are the license header at the top of each C# file, and comments that tools read, such as `// ReSharper disable` and `// <auto-generated/>`.

Rules in the build are how we keep code readable, whether a person or an AI tool writes it: both see what's wrong right away. They're warnings on your computer and errors in CI, so build with `CI=true dotnet build` in `src/cs` before you push. AI tools should always build that way. Run `dotnet test` without `CI=true`, which skips the tests that need a GPU. For a new rule, use the first of these that can do it. We don't add analyzers from others, such as StyleCop, to the SDKs:

1. An analyzer that's built into .NET. Turn it on in `Content/CodeAnalysis/CodeAnalysis.globalconfig`, as a `warning`: an `error` there would also be one on people's own computers.
2. Our own, so we have full control. Use the same setting names as JetBrains' tools when they have the same rule, and write a fix so `dotnet format` can change existing code.

Our own rules for all C# code are in `Sdks/Sdk.Analyzers`, with IDs that start with `BLSTYLE`. Similar rules have similar numbers: `BLSTYLE00xx` is for layout. Start a new hundred for a new kind of rule, and never change or reuse a number that was released, because it's in people's `.editorconfig`. Those for shaders are in `Assetyard/Assetyard.Shaders.Analyzers`. When .NET gets a rule that does the same as one of ours, use .NET's and delete ours.

A new rule can break the CI of every project that updates its SDK. Say so in the pull request, with how to fix the code and how to turn the rule off.

This repository's projects use the analyzers from source, through `Sdks/Sdk.Analyzers/FromSource.targets`. Shaders in other repositories don't use the SDKs, so the `Assetyard.Shaders` package has the analyzers too, and Assetyard runs them when it cooks a shader: add a new analyzer to the list in `ShaderSource.cs`.

### JetBrains' formatter

It's optional, and can clean up what the analyzers don't check. `.editorconfig` has the settings that make it agree with the analyzers, and `bottlenoselabs.Sdk.slnx.DotSettings` has the `Format` profile, which only changes layout. The tool needs 1 GB:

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
   config="$(dotnet msbuild src/cs/production/DnaEngine/DnaEngine -getProperty:MSBuildSDKsPath)/Microsoft.NET.Sdk/analyzers/build/config"
   diff "$config/analysislevel_11_all.globalconfig" "$config/analysislevel_12_all.globalconfig"
   ```

   That has the `CA` rules. For the `IDE` rules and their options, read the [code style rules](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/style-rules/).
3. For each new rule, decide whether it stays on: `AnalysisMode` is `all`, so new `CA` rules are errors in CI at once. Turn one off in `CodeAnalysis.globalconfig` only with a reason, in the pull request that turns it off.
4. Check whether a new rule replaces one of [our own](#code-style-rules), and whether the reasons for the rules that are turned off still hold: `git log -S` with a rule's ID finds the pull request that turned it off.
5. Look for settings in `Sdks/Content/` that are now .NET's default, and for workarounds that aren't needed anymore. Delete them.
6. Update the version everywhere: `git grep -nE "net11\.0|11\.0\.|\.NET 11"` finds `global.json`, the projects, the bindings' configuration, the workflows and the docs. Some things follow from it:
   - the oldest macOS and Linux that .NET supports: `GameMinimumMacOSVersion`, and where CI builds the native libraries;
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

CI (`.github/workflows/main.yml`) runs on Windows and Linux for every pull request, and on macOS too after a merge to `main`: macOS runners are scarce on GitHub's free plan and pull requests could wait for one for a long time. Pull requests that only change docs (`*.md`, `docs/`) skip it. If a macOS job on `main` is cancelled because no runner picked it up, rerun the failed jobs later. Its jobs:

- **Solution**: builds `src/cs` and runs its tests, with the native libraries in `lib/` first, so only the tests that need a GPU are skipped. Then it runs Paddles and cooks the games' shaders, and on Linux checks that the generated files and the engine's cooked shaders are up to date.
- **Consumer tests**: runs the script above, then `src/cs/tests/Assetyard/test.sh`, with this operating system's SDL_shadercross. Windows and macOS run the script with `TEST_SCOPE=platform`, which only runs what depends on the operating system (the tool, web API and game consumers: NativeAOT, platform packaging and native libraries); the web app and the templates are the same on every operating system, so only Linux runs them.
- **Packages**: packs every package with the release action, as a release does, with every platform's native libraries and tools, then checks them with `src/cs/tests/Packages/check.sh` and runs `src/cs/tests/ShaderCrossNative/test.sh`.
- **Publish the consumer game**: publishes the game consumer with `cs-game-publish.yml` on Linux, and runs the AppImage it produces.
- **SDL native** and the other native libraries: see [SDL](#sdl).

To lint workflows, use [actionlint](https://github.com/rhysd/actionlint).

### Trying changes in a game

`src/cs/games/Paddles` is a small game: two paddles and a ball, which are [entities](docs/games.md#entities). It uses `bottlenoselabs.Sdk.Game`, the engine and SDL from source, not from packages, so changes to either show up the next time you run it, without packing:

```bash
ext/build-sdl.sh                          # Once: the native SDL library for this computer, in lib/
dotnet run --project src/cs/games/Paddles
```

The left paddle is W and S; the right is the arrow keys, or the computer until someone presses one. Space serves and Escape quits.

`--frames <count>` lets the computer play both sides for that many frames, then prints the score and quits: CI runs it for 600 frames with `SDL_VIDEODRIVER=dummy`. Add `--screenshot <file.bmp>` to save the last frame.

Its project file imports `production/Sdks/Sdk.Game/Sdk.props` and `Sdk.targets` by path instead of `<Project Sdk="...">`. `games/Directory.Build.props` and `Directory.Build.targets` swap the DnaEngine package for project references to what it has and copy the native libraries from `lib/`.

`src/cs/games/Fireworks` launches rockets that burst into thousands of sparks, for trying the engine's [entities](docs/games.md#entities) with many of them. Systems make and destroy the sparks, which are the children of their burst. Click to launch a rocket that bursts there, press Space for a finale, and Escape to quit:

```bash
dotnet run --project src/cs/games/Fireworks
```

Its tests, in `tests/DnaEngine.Testing.Tests`, check that its systems take less than half a frame with more than 8,000 entities, and that its frames make no garbage. Its developer commands `entities`, `systems` and `garbage` give the numbers.

`src/cs/games/Lava` draws one shader over its window with SDL's GPU API, for trying Assetyard and hot reload. The shader is in C#. It needs a GPU, so CI only builds it and cooks its shaders:

```bash
ext/build-shadercross.sh                                                # Once: SDL_shadercross, in lib/
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- watch src/cs/games/Lava
dotnet run --project src/cs/games/Lava                                  # In another terminal; then edit Assets/Raw/Shaders/
```

`src/cs/games/Diorama` draws an animated 3D model made by a C# script, as an entity, lit by a sun that's an entity too, for trying `DnaEngine.Models3D.Gltf` and models' hot reload. It needs a GPU, and [Blender](https://www.blender.org) to cook the model, so CI only builds it:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- watch src/cs/games/Diorama
dotnet run --project src/cs/games/Diorama                               # In another terminal; then edit Assets/Raw/Models/Diorama.model.cs
```

Drag next to its windows to turn the camera around the model, and scroll to zoom. Open the **Entities** window to see the model and the camera as entities, and change their components.

It's also for testing other models, and how fast they are. Click **Open...** in its **Diorama** window to choose a `.glb` file from anywhere, drop one on the window, or start with one:

```bash
dotnet run --project src/cs/games/Diorama -- --model ~/Downloads/Dog.glb
```

The editor's [**Performance** window](docs/game-tools.md#the-performance-tool) has how long frames take, how long each system takes, and how much memory the game used in the last minute in RAM and on the GPU (only on macOS) and when there were garbage collections. The **Model** window below it has how long the model took to load, and how much there is to it, with how many draw calls and triangles the last frame took. **Culling** and **Levels of detail** in the **Diorama** window turn those off, to see what they save. Turn off **Wait for the screen** in the **Performance** window to compare models: with it, all that are fast enough take as long as the screen does. For numbers like those of a published game, run it with `--configuration Release` after cooking its assets: the games in `src/cs/games` have the editor in Release builds too, which `src/cs/games/Directory.Build.targets` sets for all of them with `IsEnabledImGui`. To build one as players would get it, without the editor, add `-p:IsEnabledImGui=false`. F1 hides all windows.

Add `--screenshot <file.bmp>` to save one frame and quit, or `--no-hot-reload` to keep the assets it started with.

`src/cs/games/Metropolis` is a city of boxes, for trying the engine with many [entities](docs/games.md#entities), most of which stand still: buildings, trees, pedestrians, and vehicles whose wheels are their children. It starts with 110,595 entities, and `blocks` sets how many blocks the city has along each side: 16 for 12,291 entities, and 144 for 995,331. Its shader is in C#. It needs a GPU, so CI only builds it and cooks its shader:

```bash
ext/build-shadercross.sh                                                # Once: SDL_shadercross, in lib/
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Metropolis
dotnet run --project src/cs/games/Metropolis
dotnet run --project src/cs/games/Metropolis -- --command "blocks 144"  # About a million entities
```

Fly with W, A, S and D or the arrow keys, and E and Q for up and down. Drag to look around, and scroll to move along the view. F1 shows the editor, whose [**Performance** window](docs/game-tools.md#the-performance-tool) has how long each of the city's systems takes. N switches between noon and midnight: at noon, more than 90% of the vehicles and pedestrians move, and at midnight fewer than 20%, because those that arrive park or rest for a while. What stands still isn't written, so the engine doesn't work out its transforms again. P makes the whole city the child of one entity that turns, as on a planet, so that everything is placed again each frame. Escape quits.

`measure` runs that many frames, prints how many milliseconds each step of a frame took on average, and quits:

```bash
dotnet run --project src/cs/games/Metropolis --configuration Release -- --command "day-length 0" --command "hour 12" --command "blocks 144" --command "measure 300"
```

A Debug build is several times slower. To have the editor in a Release build too, for its **Performance** window at the game's real speed, [set `IsEnabledImGui`](docs/game-tools.md#release-builds):

```bash
dotnet run --project src/cs/games/Metropolis --configuration Release -p:IsEnabledImGui=true -- --command "blocks 144"
```

`blocks`, `hour`, `day-length`, `planet` and `measure` are [commands](docs/games.md#commands-and-the-developer-menu) in every build. A Debug build also has `entities`, `active`, `placed`, `drawn`, `times`, `garbage` and `fly-to`, and its tests, `MetropolisTests` in `tests/DnaEngine.Testing.Tests`, go by the numbers that those give. To time each system, the game schedules them one after the other, with `World.Schedule(...).Wait()`. A game that doesn't need that adds them with `World.AddSystem`, and those that don't use the same components run at the same time. Vehicles turn at random at crossings and don't avoid each other, and there are no traffic lights.

[`src/cs/examples/SDL.Gpu`](src/cs/examples/SDL.Gpu/README.md) has small examples of SDL's GPU API, such as a triangle, textures and compute shaders. `GpuExamplesTests` in `DnaEngine.Testing.Tests` checks what each of them draws. It needs a GPU, so CI only builds them and cooks their shaders. To add an example, put it in `Examples/` and in the list in `Game.cs`, with its number in SDL_gpu_examples, and add a test and a line in the README. Each has to be easy to read from top to bottom, because people copy from them.

[`src/cs/examples/SDL`](src/cs/examples/SDL/README.md) has SDL's official examples in C#, such as drawing in 2D, gamepads, sound, and a few small games. What they show is the same as in C, because people compare them, but the code uses the engine's types instead of SDL's functions. If one is missing, add it to the engine. `SdlExamplesTests` checks what each of them draws or plays, also in CI. Two sounds have licenses of their own, so they're copied from the `ext/SDL` submodule when it builds, and aren't in this repository. To add an example, put it in the folder of its category and in the list in `Game.cs`, with its number in SDL's `examples/`, and add a test and a line in the README.

## SDL

SDL's C source is in the `ext/SDL` submodule, pinned to an SDL release. You only need it to build the native library; clone it with:

```bash
git submodule update --init --depth 1 ext/SDL
```

Build the native library for your computer with `ext/build-sdl.sh`. It writes `lib/<runtime identifier>/SDL/` (for example `lib/osx-arm64/SDL/libSDL3.dylib`), which `SDL.Native` packs as `runtimes/<runtime identifier>/native/`. Platforms you haven't built are left out of a local package. You need CMake and a C compiler; on Linux, also [SDL's development packages](https://wiki.libsdl.org/SDL3/README-linux).

In CI, `.github/workflows/native-library.yml` builds all six platforms of SDL, of [SDL_ttf](#sdl_ttf), of [ImGui](#imgui), of [msdf-atlas-gen](#msdf-atlas-gen), of [bc7enc](#bc7enc) and of [meshoptimizer](#meshoptimizer), each only when its inputs change: the submodule's commit and the files it's built with. A finished build comes from the store (below), then an Actions cache, and only then a build. Both are read and written on Linux, so a stored or cached platform doesn't wait for a Windows or macOS runner. Each build is an artifact named after its folder and runtime identifier, such as `SDL_ttf-native-linux-x64`; the platforms that came from the store are downloaded together, into one artifact such as `SDL_ttf-native-stored`. Jobs that need them download them and put them back in their folders with `ext/native-artifacts.sh`.

Every game references `bottlenoselabs.DnaEngine`, which brings SDL, and the test game also uses SDL_ttf, so `src/cs/tests/Consumers/test.sh` needs your computer's SDL, SDL_ttf and ImGui libraries in `lib/`: run `ext/build-sdl.sh`, `ext/build-ttf.sh` and `ext/build-imgui.sh` once first. The test games run SDL with its dummy video driver, so no window opens.

The C# bindings in `src/cs/production/Bindings/SDL/Interop/Generated/` are generated from the same headers by `bindgen/SDL/bindgen.sh`: `extract` reads SDL's C API with clang for each platform (c2ffi), `merge` combines them, and `generate` writes the C# code (c2cs). Each operating system can only extract its own platforms, so `.github/workflows/sdl-bindgen.yml` does it on Windows, macOS and Linux whenever the bindgen setup or the SDL submodule changes. It fails if the committed bindings differ from what it generates, and uploads the generated files as the `sdl-bindings` artifact; commit those, in both folders. Don't edit `Generated/` by hand. `config-extract.json` has the headers and names that are left out. The bindings are the static class `bottlenoselabs.SDL.Interop` (callers use `using static bottlenoselabs.SDL.Interop;`), 1:1 with SDL's C API, so they have SDL's own types, such as `SDL_Color`; the engine's `Rgba8U` and `Rgba32F` are laid out the same, and the engine converts them without copying. c2cs's runtime helpers, such as `CBool` and `CString`, are shared by every library of bindings: `bindgen/SDL/bindgen.sh` writes them to `src/cs/production/Bindings/Runtime/Generated/`, in the namespace `bottlenoselabs.Bindings.Runtime`, and SDL's assembly compiles them. SDL_ttf's and ImGui's bindings are generated without them.

To upgrade SDL, check out a newer release tag in the submodule, then commit it together with the regenerated bindings from the `sdl-bindings` artifact:

```bash
git -C ext/SDL fetch --depth 1 origin tag release-<version>
git -C ext/SDL checkout release-<version>
git add ext/SDL
```

`InteropTests` in `SDL.Tests` checks that the native library in `lib/` has the version of the bindings, and every function that they have: `cd src/cs && dotnet test --project tests/SDL.Tests`.

c2cs removes "Const" from the middle of the names of functions and types, such as `SDL_SetGPUBlendConstants`. `bindgen/SDL/bindgen.sh` works around it, and fails when the bindings don't have every function of the C API by its own name.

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

`bindgen/SDL_ttf/bindgen.sh` generates the bindings in `src/cs/production/Bindings/SDL.Ttf/Interop/Generated/` with the same steps as SDL's, and `.github/workflows/ttf-bindgen.yml` checks them on each platform. They leave out SDL's own types and use those of `bottlenoselabs.SDL`.

### Text with the GPU

`DnaEngine.Text` draws text with SDL's GPU API, from fonts that Assetyard cooks (see [Assetyard](#assetyard)). `GpuFont` loads a cooked font: the font for SDL_ttf, opened at 1024 pixels per em, and its atlas on the GPU. `GpuText` is a `TTF_Text` without a text engine: SDL_ttf still lays it out, with HarfBuzz, and `TextLayout` reads where it put each glyph from the text's draw operations. Those are in `SDL_textengine.h`, which the bindings leave out, because c2ffi takes its structs from `SDL_ttf.h`, which only names them: `Interop/TextData.cs` has the fields it reads, with their offsets. A draw operation has where SDL_ttf would copy the glyph's bitmap, so `TextLayout` takes the glyph's bitmap offset away to find where the glyph is on the baseline, and puts the atlas's glyph there. SDL_ttf only gives that offset by character, so a cooked font has each glyph's character, and for a glyph without one, such as a ligature, the offset itself, which Assetyard works out (see [Assetyard](#assetyard)). `TextLayoutTests` in `DnaEngine.Text.Tests` checks this without a GPU, and `TextTests` in `DnaEngine.Testing.Tests` compares the test game's text with how SDL_ttf draws it. A glyph that isn't in the atlas is drawn as glyph 0, the font's box for missing characters, which Assetyard always cooks, in the middle of the room SDL_ttf made for the glyph. That needs the glyph's character, from the draw operation's `text_offset`. In SDL_ttf 3.2.2, that offset is from the start of the glyph's line, although its documentation says it's from the start of the text, so `TextLayout` finds the glyph's line among SDL_ttf's clusters: the lowest line that starts at or above the glyph's bitmap, and that has a cluster at that offset from the line's start. A line starts at its number times the font's line skip. Then SDL_ttf moves it down by as much as its glyphs rise above the font's ascent, so its clusters' rectangles start lower than its tallest glyphs. A line's baseline, for `GpuText.GetBaseline`, is the top of its clusters' rectangles plus the font's ascent. `TextLayoutTests` checks both, also for lines that wrap and lines that SDL_ttf moved down: check them again after upgrading SDL_ttf. A cooked font also keeps, as ranges, the characters whose glyphs are in its atlas, for `GpuFont.CanDraw`. `FontMeasures` has a font's ascent, descent and line height from SDL_ttf at 1024 pixels per em, and its cap height and x-height from the cooked file.

`TextRenderer` draws texts with its own shader, in C#, which is cooked and committed like `DnaEngine.ImGui`'s (see [ImGui](#imgui)). After changing it in `Assets/Raw`, or `TextUniforms.cs`, which it includes, cook it again:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/production/DnaEngine/DnaEngine.Text
```

### Texts in each language

A game's texts are JSON files in `Assets/Raw/Texts/`, one for each language, in ICU's message format (see `DnaEngine.Text`'s README). Three files in `DnaEngine.SourceGenerators` are linked into Assetyard too, so both read texts the same way: `TextsJson.cs` reads a file with where each text is, for errors, `TextSyntax.cs` parses a text, and `TextsLanguages.cs` names languages and finds the first one. The source generators target .NET Standard 2.0 and run in the compiler, without packages such as System.Text.Json, so these read JSON and numbers themselves.

`TextsGenerator` reads the first language's file, from the `AdditionalFiles` that the package's `buildTransitive` targets add for `$(GameAssetsDirectory)/Raw/Texts/*.json`, and writes the game's `Texts` class: a property for each text, and for a text with values, a method and a `ref struct` with `ITextValues`, so values are passed without boxing. `Translations`, in the core project's `Texts/`, loads the cooked texts of one language, picks the player's, and writes a text with values into a `char` buffer that `BeginFrame` empties. When the buffer is full, it takes a new one, twice as big, so the spans that it gave earlier in the frame stay as they were. A cooked text is a `TextMessage`, already parsed, and `PluralRules` has CLDR's rules for whole numbers only: n and i are the number, and v, w, f, t, c and e are 0. `TextsFile.cs` and `LanguagesFile.cs` have the formats of the cooked files, and Assetyard compiles the same files: change `Version` in them when a format changes. `TextsCooker` in Assetyard fills what a translation lacks, or has a mistake in, from the first language, so the game loads one file for a language. `TextsCookerTests` and `CldrPluralsTests` in `Assetyard.Tool.Tests`, and `TranslationsTests` and `TextsGeneratorTests` in `DnaEngine.Tests`, test them, and `OutpostTests` switch Outpost to French.

### Game UI

`DnaEngine.UI` draws user interfaces for games with the GPU: `GameUI` lays out what a frame describes, and draws it with its own shader, in C#, and `TextRenderer`. Each box is two triangles a little bigger than it, for its glow and its smooth edge, and the shader draws its shape as a distance from its edge, in the panel's units, so it's sharp at any size and angle, as texts are. Lines are boxes turned along them. A panel's boxes are drawn in batches, one for each image in a row, with a white texture for boxes without one, then its texts over them.

Layout keeps what's drawn in lists, and a container that ends moves what's in it, such as to the middle of a grid's cell, so nothing is measured twice. Events come between frames, so the mouse and the focus find buttons where the last frame put them. On a panel in the world, the mouse is a ray from the camera, through the inverse of the panel's transform and the camera's view and projection, which crosses the panel where its z is 0. Nothing in a frame makes garbage: `OutpostTests` in `DnaEngine.Testing.Tests` checks it, with the rest of what Outpost shows, and `UIShaderTests` checks the shader on the CPU.

The shader is cooked and committed like `DnaEngine.Text`'s. After changing it in `Assets/Raw`, or `UIUniforms.cs`, which it includes, cook it again:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/production/DnaEngine/DnaEngine.UI
```

To upgrade SDL_ttf, check out a newer release tag in the submodule, as for SDL, and commit it with the regenerated bindings from the `ttf-bindings` artifact. Check that `SDL_textengine.h` has the same fields as `Interop/TextData.cs`. If it has other libraries in it, add their licenses to `ext/build-ttf.sh`, the checks in `main.yml`, and [Licenses](docs/licenses.md). Assetyard works out glyphs' offsets as FreeType does, and which glyphs HarfBuzz can put in place of others (see [Assetyard](#assetyard)): run `Assetyard.Tool.Tests` after upgrading, and check HarfBuzz's list of the features it turns on by itself against `GlyphSubstitutions.cs`.

## Native libraries

The scripts in `ext/` build each native library and tool into a folder of its own, `lib/<runtime identifier>/<name>/`, named after its submodule in `ext/`: `SDL`, `SDL_ttf`, `imgui`, `SDL_shadercross`, `msdf-atlas-gen` and `meshoptimizer`; and `bc7enc`, after the tool of `ext/bc7enc_rdo`. The licenses of what's in one are in its `licenses/` folder. A package or a test picks the files it needs from those folders; in a game's folder, the libraries are next to each other.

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
| `build-bc7enc.sh` | Nothing: it's one file | Nothing |
| `build-meshoptimizer.sh` | Nothing: it's one library, which needs no other | Nothing |

Ubuntu 22.04's `patchelf`, which CI builds Linux with, once mixed up the names when one run changed a library's own name, a needed library's name and where it looks, all at once. So `build-ttf.sh` makes one change per run, and fails if the names aren't right afterwards.

A library also must not need what players may not have. On Linux, that's a newer glibc than Ubuntu 22.04's, which `native-library.yml` checks for SDL, SDL_ttf, ImGui, msdf-atlas-gen, bc7enc and meshoptimizer. SDL_ttf, msdf-atlas-gen, bc7enc and meshoptimizer have C++ in them, so `build-ttf.sh`, `build-msdf.sh`, `build-bc7enc.sh` and `build-meshoptimizer.sh` also check that they don't need the C++ runtime on Linux, or the Visual C++ runtime on Windows.

To check a library from CI on a Mac, download its artifact from the run: `gh run download <run> --name SDL_ttf-native-linux-x64`. LLVM's tools read all three formats: `brew install llvm`, then `$(brew --prefix llvm)/bin/llvm-readelf -d` for Linux and `$(brew --prefix llvm)/bin/llvm-readobj --coff-imports` for Windows. `otool` reads macOS's.

## Running games without a window

To try a game without a window in front of what you're doing, such as from a script, set `BOTTLENOSELABS_DNAENGINE_HIDDEN=1`, or `ApplicationOptions.IsHidden` in code. The game updates and draws as usual, but never shows a window or comes to the front. It still needs a GPU:

```bash
BOTTLENOSELABS_DNAENGINE_HIDDEN=1 dotnet run --project src/cs/games/Diorama   # Runs until Ctrl+C
dotnet run --project src/cs/games/Diorama -- --screenshot diorama.bmp   # Always hidden; saves one frame and quits
```

## The engine

DNA Engine is built on the bindings in `src/cs/production/Bindings`, and is what games are made of. It's two packages, so that there are few to release:

- `src/cs/production/DnaEngine/Package` is the `bottlenoselabs.DnaEngine` package. It has no code: it packs the assemblies of other projects, listed in `Package.props`, which are always released together, and the source generators. They stay separate projects so each only uses what it should: `ImGui` doesn't know SDL, and `DnaEngine.Models3D.Gltf` only uses the engine's public API, for example. To add one, add it to `Package.props`, and to the check in `main.yml`. The `DnaEngine` project's package ID is `bottlenoselabs.DnaEngine.Main`, because NuGet tells projects apart by their package IDs, and `bottlenoselabs.DnaEngine` is the package's. It isn't packed on its own.
- `src/cs/production/Sdks/Sdk.Game/Dna/Framework` is the `bottlenoselabs.Sdk.Game.Dna.Framework` package, which `Sdk.Game` references in every game, and the `DnaEngine` package depends on. It carries `Sdk.Game.Analyzers` as an analyzer, and `buildTransitive/bottlenoselabs.Sdk.Game.Dna.Framework.targets`, which the engine's projects, tests and the games in this repository import too. That gives games the framework's namespaces without a `using`, sets `IsEnabledChecks` and shows it and `ProjectDir` to the analyzers, and allows interceptors in `bottlenoselabs.Sdk.Game.Generated`: there, `MemoryCallSiteGenerator` intercepts each call that leaves out a last `MemoryCallSite callSite = default` parameter, and passes the file, relative to the project, and the line, only when checks are on.
- `DnaEngine.Editor` is the `bottlenoselabs.DnaEngine.Editor` package, which depends on `bottlenoselabs.DnaEngine`.

The SDK adds both to every game. The bindings, `bottlenoselabs.SDL` and `bottlenoselabs.SDL.Ttf`, are packages of their own, for apps that don't need the engine. They only have what's generated from the C headers, and what loads the native libraries; anything that's easier to use goes in the engine.

The world follows what was written with a counter, `World.NextChangeTick`. Each `Table` keeps the counter's value of the last write for each chunk and column, and one for each whole column, which a system that goes through every chunk sets instead of one for each chunk. All of that happens on the main thread, so it needs no locks: a system's chunks are marked when it's scheduled, before its batches run, and what gives a `ref` on the main thread, such as `World.GetRef`, marks the entity's chunk. What gives a `ref readonly`, such as `World.Get`, marks nothing, and `ReadOnlyReferenceAnalyzer` warns about a method that would change a copy through one (`BLDNA0025`). A query with `[Changed<T>]` terms only gets batches for the chunks that were marked after `SystemQuery.LastRunTick`, the value from when it was last scheduled. Something new that writes components has to mark them: `ChangeDetectionTests` has a test for each way.

The world works out `WorldTransform3D` and `WorldTransform2D` after each frame's systems, in `World.Transforms.cs`: a system for each, which asks for the changes of the transform and of `Parent`. A batch goes through a chunk that changed. It skips an entity that moves with a parent above it that changed too, and places the others and everything below them, so one batch writes each entity, and two threads never write the same one. Its batches mark the world transforms of the children that they place, which is the one place where a worker thread marks. Changing which entities have a world transform has to mark their children's `Parent`, as `World.MoveTo` does. `World.PlacedTransformCount` is how many world transforms the last frame worked out, and `TransformChangeTests` checks with it that each entity is placed once, and compares a hierarchy that changes at random with one that's placed from the start. `ComponentType.Companion` is what gives an entity a `WorldTransform3D` with its `Transform3D`, and takes it away with it.

`ModelRenderer` in `DnaEngine.Models3D.Gltf` draws models with its own shader, in C#, which is cooked, committed and checked by CI like `DnaEngine.ImGui`'s (see [ImGui](#imgui)). Diorama and the editor's model viewer both draw with it. After changing the shader in `Assets/Raw`, or `ModelUniforms.cs`, which it includes, cook it again:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf
```

It skips the parts whose box a `Frustum` can't see ([culling](src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md#culling)). The frustum is made from the model's world matrix times the camera's view-projection, so it takes boxes in the model's space, and no box is moved to the world. `GltfReader` makes a box for each bone of a part, around the vertices that the bone moves (`GltfJointBox`), and `GltfRig` one around each morph target's offsets. `GltfPose.GetPartBounds` moves each bone's box with its bone, larger by the morph targets at their weights, and takes the box around them all. A skinned vertex is between the places where its bones would each put it, so it's in that box in any pose; the box is a little larger again, because the weights of a vertex are rounded to 16 bits and may not add up to 1. A pose at rest gives the part's own box, which is exact. `GpuModelPoseData.Upload` keeps the boxes of what it uploaded, which are the ones that `Draw` asks about. `GltfPartBoundsTests` skin every vertex on the CPU, and check that it's in its part's box.

The [crash watcher](docs/games.md#when-the-game-crashes) is in `DnaEngine/Crashes`. The game tells it how it ended through the watcher's standard input: `exited`, or `exception` and the error on the next line, or on Windows `crash` and where it crashed. Nothing at all means that it crashed without saying so. On macOS and Linux, the game starts it with `posix_spawn`, not SDL's process API, which closes every file descriptor after stderr in the new process: the watcher gets the game's stderr as file descriptor 3. On Windows, it starts with SDL's process API, and stderr doesn't go through it, as a published game has none there. `CrashWatcherTests` in `DnaEngine.Testing.Tests` run the test game without a test, so that it starts the watcher, and crash it in each way. On macOS, they leave crash reports in `~/Library/Logs/DiagnosticReports`.

macOS keeps at most 25 crash reports of a process name, which for the test game is `dotnet`. Its `osanalyticshelper` has their list in memory, and its log says what it does with each crash: `/usr/bin/log show --last 5m --predicate 'process == "osanalyticshelper"'`.

- **With 25, a crash like an earlier one mostly gets no report.** macOS raises the `Multiple` extended attribute of the first report with the crash's signature instead. `MacOSCrashReportSearch` finds that report: it was created before the game started and changed after the game ended. A Mac that has run these tests about eight times stays in this state.
- **The search first waits 3 seconds for a report of the game itself.** For a crash of a new kind, macOS removes a duplicate report to make room, which also changes an earlier report of another crash.
- **Two games of the same name that crash within seconds can't be told apart,** as an earlier report doesn't have the game's process ID. With two reports that changed, the watcher uses neither.
- **Don't delete the `dotnet` reports in `~/Library/Logs/DiagnosticReports`.** macOS goes on counting them, and then has no report to count a crash on, so nothing says how the game crashed. `CrashWatcherTests` skip that test then, and say why. Restarting the Mac should end it, since the list is in memory.
- **`MacOSCrashReportSearchTests` in `DnaEngine.Tests`** make such reports in a folder of their own. They only run on macOS, which CI has for `main` and not for pull requests.

On Windows, the game also tells the watcher [where a crash in native code happened](docs/games.md#where-a-crash-in-native-code-happened-on-windows), from an unhandled-exception filter in `CrashWatcher.Windows.cs`. Windows calls the filter on the thread that crashed, and afterwards the filter calls the one that was set before it.

- **The message** is `crash`, then a line with the exception's code, its address and what it accessed, then a line for each stack frame: its address, the address where its module is loaded, and the module's file name. `WindowsCrash` writes and reads it.
- **On x64,** the filter unwinds a copy of the exception's context with `RtlLookupFunctionEntry` and `RtlVirtualUnwind`, so the stack starts where the game crashed, not in Windows' exception code. When the first address has no unwind data, as after a call through a bad pointer, the caller's address is at the top of the stack. After that, it stops at an address without unwind data. The offsets into the context are for x64 only, and the copy has only the context's fixed part, so its flags say so.
- **On Arm64,** it asks `RtlCaptureStackBackTrace` instead, and keeps the frames from the exception's address on. No test runs this: CI has no Windows on Arm64.
- **The filter allocates nothing,** and it doesn't flush the pipe, which would wait until the watcher has read it. `TellWindowsCrashes` runs all of it once when the watcher starts, on a made-up stack of two frames, so that nothing in it is compiled or loaded for the first time during a crash.
- **With JIT, .NET ends the game before the filter** when the exception passes a C# frame, in `ProcessCLRException` of the runtime. So `CrashWatcherTests` crash on a thread that native code made, in `strlen` of `ntdll.dll`, and `tests/Consumers/test.sh` crashes the published game, which NativeAOT compiled, with `--crash`. Both only check the stack on Windows.

[Frame captures](docs/games.md#capturing-a-frame-for-a-gpu-debugger) are in `DnaEngine/GPU`. `MetalFrameCapture.cs` calls Metal's `MTLCaptureManager` through the Objective-C runtime, with `objc_msgSend` from `libobjc`, since the engine has no native code of its own. `Metal.cs` has those functions, and `GpuDevice.MeasureMemory` asks the Metal device for its `currentAllocatedSize` with them.

- **SDL doesn't give its Metal device,** so the capture is of the device that SDL chose, found the way SDL finds it: `MTLCreateSystemDefaultDevice`, which gives the same object each time, or the first low-power device of `MTLCopyAllDevices` for a GPU device with `IsLowPowerMode`. No test runs the low-power path, which needs a Mac with two GPUs.
- **Metal only allows captures in a process with `MTL_CAPTURE_ENABLED`,** or with `MetalCaptureEnabled` in its `Info.plist`. It reads the variable when the process first uses Metal, which a game's first window does, before its GPU device. So `Application.Run` sets it before `SDL_Init`. Processes that the game starts afterwards, such as Assetyard from the editor, get it too.
- **Metal captures the command buffers that are made after the capture starts and committed before it stops.** `Application.Update` starts it before the frame's uploads and stops it after `OnDraw`.
- **All of it is behind `Commands.IsEnabledDeveloperCommands`,** so NativeAOT leaves it out of players' builds. To check, publish a game that uses the GPU API with `-p:IsEnabledDeveloperCommands=false`, and look for `MTLCaptureManager` in the executable. The games here keep developer commands in Release, so without the property it's there.
- **`FrameCaptureTests` in `DnaEngine.Testing.Tests` capture frames of the test game.** They need a GPU, so CI skips them. They check that Metal writes the capture, not what's in it: only Xcode reads one.

## Testing games

[Testing games](docs/testing-games.md) explains `src/cs/production/DnaEngine/DnaEngine.Testing`, and how to write tests that always go the same way. This repository's are in `tests/DnaEngine.Testing.Tests`; `PaddlesTests` and `DioramaTests` are examples. A script outside of `src/cs` can use it from source:

```csharp
#:project /path/to/sdk/src/cs/production/DnaEngine/DnaEngine.Testing/DnaEngine.Testing.csproj
using bottlenoselabs.DnaEngine.Testing;

using var game = GameDriver.StartProject("/path/to/sdk/src/cs/games/Paddles");
game.Step(60);
Console.WriteLine(game.SendCommand("score"));
```

Games with SDL's GPU API need a GPU, so those tests are skipped in CI. The others run there with SDL's dummy video driver, as here:

```bash
cd src/cs
dotnet test --project tests/DnaEngine.Testing.Tests
SDL_VIDEODRIVER=dummy dotnet test --project tests/DnaEngine.Testing.Tests     # As in CI, without a GPU
```

A test that a game's frames make no garbage measures with `Garbage.AssertFramesMakeNone`, as `FireworksTests` and `MetropolisTests` do, and the game gives the bytes with a developer command, `garbage`. .NET's JIT makes garbage in the first seconds: while it profiles code, before it optimizes it, the editor's text allocates 24 bytes for each number in it. A test's frames go many times faster than a player's, so a number of frames can end before the JIT does. The function measures until a group of frames makes none, for up to 30 seconds.

The test and the game talk over a named pipe, whose name is in the environment variable `BOTTLENOSELABS_DNAENGINE_TEST_PIPE`. The game's side is `src/cs/production/DnaEngine/DnaEngine/Testing`. When the commands change, change `TestProtocol.Version`.

Games commit recordings of input (`.dnainput`) for their tests, and replay them with later versions of the engine. `InputRecordingFormat.cs` has their format: when it changes, change `Version` in it, so that a recording of the old format isn't replayed as one of the new. A change to one of SDL's structs of events changes it too. `InputRecordingTests` in `DnaEngine.Tests` checks the format against `Recordings/EachKindOfRecord.dnainput`, and says where to copy the recording of a new version. Before you do, rename the old one after its version, such as `EachKindOfRecordVersion2.dnainput`, and add that version to `ARecordingOfAVersionBeforeIsReadAsItWasRecorded`, so that recordings of every version that's still replayed are read as they were. A recording has the player's languages, from `SDL_GetPreferredLocales`, each time the game asks for them, as it has the clipboard's text, and a replay gives the game those: so `SDL_EVENT_LOCALE_CHANGED` is recorded with the player's input, and the computer's is ignored during a replay.

## ImGui

[Dear ImGui](https://github.com/ocornut/imgui) is in the `ext/imgui` submodule. It's C++, which C# can't call, so `ext/dcimgui` has a C API for it, copied from a [dear_bindings](https://github.com/dearimgui/dear_bindings) release. Build both as one native library, then run the tests:

```bash
git submodule update --init --depth 1 ext/imgui
ext/build-imgui.sh
cd src/cs && dotnet test --project tests/ImGui.Tests
```

`bindgen/ImGui/bindgen.sh` generates the bindings in `src/cs/production/Bindings/ImGui/Interop/Generated/` with the same steps as SDL's, and `.github/workflows/imgui-bindgen.yml` checks them on each platform. It leaves out the functions with a C format string, such as `ImGui_Text`, because C# can't pass variable arguments to them safely. Use the ones that take plain text, such as `ImGui_TextUnformatted`.

`src/cs/production/Bindings/ImGui` has those bindings, and `Gui`: controls that take C# strings and `ref` values instead of pointers. Add controls there as tools need them. It doesn't know SDL.

`src/cs/production/DnaEngine/DnaEngine.ImGui` is only for what needs both: it gives ImGui SDL's input, opens its windows, and draws it with SDL's GPU API. [Game tools](docs/game-tools.md) explains how games use it.

The native library is in the DnaEngine package for all six platforms. `buildTransitive/bottlenoselabs.DnaEngine.targets` in that project leaves it out of Release builds, unless the game sets `IsEnabledImGui`, as `src/cs/games/Directory.Build.targets` does for the games here.

Its shader is in C#. Assetyard cooks it, and the cooked file is committed, so it's part of the assembly. After changing it in `Assets/Raw`, or `ImGuiUniforms.cs`, which it includes, cook it again:

```bash
dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/production/DnaEngine/DnaEngine.ImGui
```

CI cooks it again on Linux, and fails when the result isn't what's committed. macOS and Linux write the same bytes. Windows has another build of the shader compiler, so if CI fails after cooking there, cook on one of the others. Also cook again after upgrading SDL_shadercross.

To upgrade ImGui, check out a newer `-docking` tag in the submodule, copy `dcimgui.h` and `dcimgui.cpp` from the dear_bindings release for that version, and update the versions in `ext/dcimgui/README.md` and `ImGui.Tests`. Commit it all together with the regenerated bindings.

## Editor

`src/cs/production/DnaEngine/DnaEngine.Editor` shows tools for making a game over it, with `DnaEngine.ImGui`. [Game tools](docs/game-tools.md#the-editor) explains what they do and how games use them. Every game here does; F1 shows and hides them. `DnaEngine.ImGui` draws them with the GPU API, or for Paddles and Fireworks with SDL's renderer, through `SDL_RenderGeometryRaw`.

In Debug, once its Assets window is open, it runs `assetyard watch --json` for the game's project, in a process of its own, and reads a line of JSON for each thing that happens. Those lines are `LogEvent` in Assetyard and `AssetyardEvent` in the editor: change them together. Assetyard stops when its input is closed, so it doesn't outlive a game that crashes. The games here run this repository's own build of Assetyard, not an installed one: in Debug, `src/cs/games/Directory.Build.targets` builds it with each game that has raw assets, and gives the game its path as the runtime setting `bottlenoselabs.DnaEngine.Editor.AssetyardPath`.

The model viewer draws with `ModelRenderer` from `DnaEngine.Models3D.Gltf`, as Diorama does (see [The engine](#the-engine)).

The [performance tool](docs/game-tools.md#the-performance-tool) is `PerformancePanel`, with `FrameHistory`, `SystemList` and `MemoryHistory`, which have no ImGui in them, so `DnaEngine.Editor.Tests` tests them. What it shows comes from the engine:

- **Systems:** while `World.IsMeasuringSystems` is set, which the panel does while it's open, each thread that runs a system's chunks adds its time to the system's `SystemQuery`, and the main thread adds the time that applying the system's changes took. `World.BeginFrame` makes those the `SystemMeasurement` of the last frame. A thread adds its time before it marks one of a run's last chunks as done, as many of them as there are threads, so all of a run's time is in before the main thread goes on, and a frame's numbers are exact. `SystemMeasurementTests` in `DnaEngine.Tests` checks them.
- **The wait for the screen:** `GpuCommandBuffer.TryGetSwapchainTexture` times SDL's wait, and the panel takes it from the window's `GpuSwapchain` each frame.
- **The GPU's memory:** `GpuDevice.MeasureMemory`.

## Assetyard

`src/cs/production/Assetyard/Assetyard.Tool` is a .NET tool that cooks a game's assets, from `Assets/Raw` into `Assets/Cooked` with the same folders and names: `assetyard cook` once, or `assetyard watch` while the game runs. It compiles shaders with SDL_shadercross (see below), and cooks models by running `Blender/cook_model.py` in the computer's Blender, which isn't in the packages. A C# model script runs first: `Model.Save` writes the model as JSON, and `Blender/model.py` makes it in Blender. When that JSON changes, change `Format` in `Model.cs`, `FORMAT` in `model.py`, and the check in `test.sh`. Files with nothing to cook are copied as they are.

Cooked fonts are `.font` files, from `.ttf` and `.otf` files: the font, for SDL_ttf to lay text out, and an atlas of its glyphs as multi-channel signed distance fields (MSDF), drawn by [msdf-atlas-gen](#msdf-atlas-gen). `FontFile.cs` in `DnaEngine.Text` has their format, and Assetyard compiles the same file, as for shaders: change `Version` in it when the format changes. The atlas has glyphs by their numbers in the font, which is what SDL_ttf lays text out with, so `CharacterMap.cs` reads which glyph each character is, and the file has a glyph's character, when it has one, for SDL_ttf to give its size by. Each glyph is drawn twice, in one image: with sharp corners in red, green and blue, and as a plain distance in alpha. Where they disagree by more than a pixel, between the pixels where a GPU blends them, the glyph has outlines that overlap, and the sharp one has flaws there: `FontCooker` then copies alpha into the other three channels for that glyph. The plain distance changes as fast as the one SDL_ttf draws with `TTF_SetFontSDF`, so a game can draw glyphs that aren't in the atlas with SDL_ttf and the same shader.

A font can put other glyphs in place of characters' own, such as a ligature for "fi", with the lookups of its `GSUB` table, which HarfBuzz, in SDL_ttf, applies while it lays a text out. `GlyphSubstitutions.cs` adds to the glyphs it cooks every glyph that those lookups can make from them, until there are no more: the lookups of the features that HarfBuzz turns on by itself, in `hb-ot-shape.cc` and its shapers' files, and of the features that a script or language requires. A lookup that depends on the glyphs around it is followed whenever the first glyph it changes is among them, without checking the others: that can cook a few glyphs that no text draws, so that none that the lookups make are left out. `GlyphSubstitutionsTests` checks each kind of lookup. A cooked glyph that is a character's own in the font's `cmap` keeps that character, so `CanDraw` says the font draws it, such as U+FB02 for "ﬂ". For a glyph without a character, SDL_ttf can't give its bitmap offset, so the file has it: `GlyphOffsets.cs` works it out from the glyph's outline as FreeType does without hinting, at the 1024 pixels per em that the engine opens fonts at. FreeType scales each point of the outline with its own fixed-point rounding (`FixedPoint.cs`), takes the box around all the points, the control points of curves too, and rounds its left side down and its top up, to the pixel. `GlyphBoxes.cs` reads the boxes of glyphs' outlines, from `TrueTypeOutlines.cs` or `CffOutlines.cs`. `TrueTypeOutlines.cs` reads `glyf` outlines, with composite glyphs and the left side bearing that FreeType moves a glyph by, and `CffOutlines.cs` reads the Type 2 charstrings of `CFF` and `CFF2` tables, with what they call, the accents of `seac` and the defaults of variable fonts' blends. What it can't read, such as charstrings with arithmetic, it leaves out, and the cook says which glyphs those are. `GlyphOffsetsTests` checks that they're SDL_ttf's for every glyph that has a character, in KenVectorFuture and in the fonts in `src/cs/tests/Assetyard.Tool.Tests/Fonts/`, which have each kind of substitution and outline. The file also has the font's cap height and x-height, for `GpuFont`, from `LetterHeights.cs`: the font's own, in its `OS/2` table from version 2 on, or else how high its H and its x are. `LetterHeightsTests` checks both, with the test fonts' H and x, and their `OS/2` table changed. The test fonts also have an Á that rises above their ascent, for `TextLayoutTests`. They're made by `make_fonts.py` in that folder, with [fontTools](https://github.com/fonttools/fonttools): run it with Python after `pip install fonttools` to make them again. It makes the same files each time.

Cooked textures are `.texture` files, compressed with [bc7enc](#bc7enc): BC7 for colors, BC5 for normal maps and BC4 for one value, with mipmaps. They're cooked from PNG images that have settings, `<name>.png.json`, and from the images of models. `TextureFile.cs` in the engine (`DnaEngine`) has their format, and Assetyard compiles the same file: change `Version` in it when the format changes. Assetyard reads PNG images itself (`Png.cs`), makes the mipmaps (`Mipmaps.cs`), and has bc7enc compress strips of an image's rows, several at once, since bc7enc uses one CPU core (`TextureEncoder.cs`). `ModelTextures.cs` compresses each image of a cooked model for what its materials use it for, and puts the texture in the `.glb` in its place, with the glTF extension `DNAENGINE_texture`, which `GltfReader` reads; images that a material shows sharp stay as they are, as compression blurs pixel art. The engine decompresses them on the CPU for GPUs that can't read them (`TextureDecoder.cs`), such as many phones': `CookedTextureTests` in `DnaEngine.Testing.Tests` compares that with what the GPU reads.

Cooked models' meshes are optimized with [meshoptimizer](#meshoptimizer), after their textures (`ModelMeshes.cs`). Each primitive of triangles whose vertices no other primitive uses (`MeshPrimitive.cs`) has the vertices that are the same in every attribute and morph target merged, and gets levels of detail: each simplified from the one before, to about half its triangles, as long as that leaves out at least a quarter of them. They're in the glTF extension `DNAENGINE_lod`, with how far their triangles are from the primitive's, in the units of the model, and `GltfReader` reads them. The triangles of each level are ordered for the GPU's vertex cache, and the vertices in the order that the triangles first use them, from the coarsest level's, as meshoptimizer's documentation says for levels that share vertices: that costs some of the compression of the indices. Then the data of every accessor, animations' too, is compressed with `KHR_meshopt_compression`, each kind of data with the filter and the number of bits in `MeshEncoding.cs`, and normals and tangents as integers, with `KHR_mesh_quantization`; images stay as they are, as they're compressed already. Vertex colors don't use the extension's COLOR filter: Blender 5.3 decodes it as the EXPONENTIAL one, so it would import them wrong. The engine decompresses a model while it loads it, with its own C# (`MeshDecoder.cs`), written from the extension's specification, so games don't need meshoptimizer. `ModelMeshesTests` in `Assetyard.Tool.Tests` checks that the engine reads cooked models as it read them before, and `MeshCompressionTests` that the engine's decoder reads what meshoptimizer compressed.

Cooked shaders are `.shader` files. `ShaderFile.cs` in the engine (`DnaEngine`) has their format, and Assetyard compiles the same file, so one can't change without the other. When the format changes, change `Version` in it, and cook the committed shaders of `DnaEngine.ImGui`, `DnaEngine.Text`, `DnaEngine.UI` and `DnaEngine.Models3D.Gltf` again. `assetyard extract` writes what's in one to files.

Shaders in C# are an experiment. `ShaderSource` compiles one with Roslyn, against the .NET that runs Assetyard and `Assetyard.Shaders`, so no project is built, and it's as fast to cook as HLSL. `ShaderTranslator` then writes HLSL from the compiler's operations, not its syntax, so conversions and overloads are already resolved. Anything that it doesn't know is an error, never a guess. It's in `Assetyard.Shaders.Analyzers`, because `ShaderAnalyzer` runs it too: editors show the errors of the translation itself, not of a copy of its checks. Assetyard runs the analyzer before it cooks, with the `.editorconfig` files that apply to the shader. Errors are for shaders that can't be cooked, and warnings for code that's hard to read (`ShaderReadability`). To add a function, add it to `Shader.cs` with `[Hlsl("...")]`, and with C# that gives the same result, for running shaders in tests. To see the HLSL of a shader, use `assetyard extract Lava.shader.cs`. Matrices have the same rows in HLSL as in .NET, and `A * B` is `mul(A, B)`. `MatrixTests` in `DnaEngine.Testing.Tests` compares what the GPU makes of `Matrices.shader.cs` with the same code on the CPU: add what a shader can do with matrices there too. `TextureTests` does the same for `Textures.shader.cs`, with each kind of sampler, and for `ComputeTextures.shader.cs`, which writes textures for it, and `StorageTests` for `Storage.shader.cs`, and for `Compute.shader.cs`, which writes what that one shows. Storage buffers are a `ByteAddressBuffer` in HLSL, with a function that reads each field from where C# has it: a `StructuredBuffer` would have padding that C# doesn't.

Assetyard's README explains how games use it.

It's packed as one package per platform, plus a small one that points to them, so `dotnet tool install` downloads only the user's platform. Each platform package carries that platform's SDL_shadercross, msdf-atlas-gen, bc7enc and meshoptimizer from `lib/<runtime identifier>/`, in `shadercross/`, `msdf-atlas-gen/`, `bc7enc/` and `meshoptimizer/` next to the tool. The packages are framework-dependent, so all six pack on any computer: a local pack only has the tools for the platforms in `lib/`, and releases set `RequireShaderCrossTools`, `RequireMsdfAtlasGenTools`, `RequireBc7EncTools` and `RequireMeshOptimizerLibrary` to fail unless every package has its own.

To try it from source, build it and run `dotnet artifacts/bin/Assetyard.Tool/debug/Assetyard.dll cook <folder>`. To try it as users install it, pack it and run `src/cs/tests/Assetyard/test.sh`, which CI also runs on each operating system. CI has no Blender, so it only runs the model scripts, and skips cooking them: run the script on a computer with Blender after changing that.

```bash
ext/build-shadercross.sh                          # Once: SDL_shadercross for this computer, in lib/<runtime identifier>/SDL_shadercross/
ext/build-msdf.sh                                 # Once: msdf-atlas-gen for this computer, in lib/<runtime identifier>/msdf-atlas-gen/
ext/build-bc7enc.sh                               # Once: bc7enc for this computer, in lib/<runtime identifier>/bc7enc/
ext/build-meshoptimizer.sh                        # Once: meshoptimizer for this computer, in lib/<runtime identifier>/meshoptimizer/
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

To upgrade Blender, run both steps with the new version, then `dotnet test --project tests/Assetyard.Models3D.Blender.Tests` from `src/cs`. It sets every setting of every modifier, and checks in Blender that each one arrives. CI has no Blender and skips that test, so run it on your computer. If the new version's glTF importer decodes the COLOR filter of `KHR_meshopt_compression`, `MeshEncoding.EncodeColors` can use it, to make vertex colors smaller.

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

## bc7enc

[bc7enc_rdo](https://github.com/richgel999/bc7enc_rdo) compresses textures to the BC formats that GPUs read compressed. Assetyard runs its command line tool, bc7enc, to cook textures; games don't have it, only what it cooked. Its source is in the `ext/bc7enc_rdo` submodule, pinned to a commit, because it has no releases. Build it for your computer:

```bash
git submodule update --init --depth 1 ext/bc7enc_rdo
ext/build-bc7enc.sh
```

It writes `lib/<runtime identifier>/bc7enc/`: the tool, with the C++ runtime inside it on Windows and Linux, and the licenses of what's in it. It's built with this repository's own CMake file, `ext/bc7enc/CMakeLists.txt`, because bc7enc_rdo's always uses OpenMP: the tool would then need an OpenMP library that not every computer has, and Apple's compiler has none. Without it, bc7enc uses one CPU core, so Assetyard runs several at once. It's also built without `bc7e.ispc`, which needs Intel's ISPC compiler, as bc7enc_rdo's own CMake file does by default: its BC7 then comes from `bc7enc.cpp`, which uses 4 of BC7's 8 modes and compresses a little less well. The submodule has a copy of ISPC for Windows, `ispc.exe` (39 MB), which cloning it downloads, and which isn't used. Assetyard doesn't use rate-distortion optimization (bc7enc's `-z`), which makes textures smaller once they're compressed with zlib, by making them look worse.

To upgrade it, check out a newer commit in the submodule and run `ext/build-bc7enc.sh`, then the tests that compress textures: `src/cs/tests/Assetyard.Tool.Tests` and `src/cs/tests/Assetyard/test.sh`. If its command line or the DDS files it writes changed, change `TextureEncoder.cs`.

## meshoptimizer

[meshoptimizer](https://github.com/zeux/meshoptimizer) makes meshes faster for GPUs to draw, simplifies them, and compresses them. Assetyard calls its library to cook models' meshes ([Assetyard](#assetyard)); games don't have it, only what it cooked. Its source is in the `ext/meshoptimizer` submodule, pinned to a release. Build it for your computer:

```bash
git submodule update --init --depth 1 ext/meshoptimizer
ext/build-meshoptimizer.sh
```

It writes `lib/<runtime identifier>/meshoptimizer/`: the library, with the C++ runtime inside it on Windows and Linux, and its license. It's built with meshoptimizer's own CMake file, as a shared library that only has the functions that meshoptimizer keeps stable (`MESHOPT_STABLE_EXPORTS`). Assetyard loads it from `meshoptimizer/` next to itself, or from the path in the `ASSETYARD_MESHOPTIMIZER` environment variable, and calls it in `MeshOptimizer.cs`. Without it, models are cooked with their meshes as Blender exported them, and Assetyard says why. In CI, `native-library.yml` builds it like bc7enc.

To upgrade it, check out a newer release tag in the submodule and run `ext/build-meshoptimizer.sh`, then the tests that optimize meshes: `src/cs/tests/Assetyard.Tool.Tests`, `src/cs/tests/DnaEngine.Models3D.Gltf.Tests` and `src/cs/tests/Assetyard/test.sh`. If a function that Assetyard calls changed, change `MeshOptimizer.cs`. Keep the version of its vertex codec that Assetyard asks for one that `MeshDecoder.cs` reads.

## CLDR

[CLDR](https://cldr.unicode.org), Unicode's data about languages, has the rules for which plural category a number is in, for each language. Assetyard has CLDR's `plurals.json` and `ordinals.json` in it, from `ext/cldr/`, and cooks a language's rules into its texts (`CldrPlurals.cs`). Games run with `InvariantGlobalization`, which leaves out ICU and its copy of the rules. To upgrade them, copy both files from `cldr-json/cldr-core/supplemental/` in a newer release of [cldr-json](https://github.com/unicode-org/cldr-json), and its `LICENSE` to `ext/cldr/LICENSE.txt`, change the release in `ext/cldr/README.md`, and run `src/cs/tests/Assetyard.Tool.Tests`: `CldrPluralsTests` checks every sample number that CLDR gives, for each rule of each language. If a rule has an operand or a form that `CldrPlurals.ParseRule` doesn't read, it says so.

## Releasing

Releases are published to NuGet.org by the **Release** workflow (`release.yml`), run by hand from the Actions tab on `main`. It uses NuGet trusted publishing; the policy on NuGet.org names `release.yml`. It doesn't build or test again: it checks that the **Main** workflow passed for the same commit on `main`, and packs with the native libraries from that run. Wait for Main to pass before you release. It packs the SDKs, the engine, SDL and the templates with one version (by default the next one of this month, for example `26.12.0`: the year, the month, and a number that starts at 0), pushes them to NuGet.org, and creates a GitHub release with the tag `v<version>`. Other repositories pin the reusable workflows to that tag.

Each package has the license texts of what's in it, and CI checks that. When you add code from others to a package, add its license text to the package and to [docs/licenses.md](docs/licenses.md), and its SPDX name to `PackageLicenseExpression` if it's a different one.
