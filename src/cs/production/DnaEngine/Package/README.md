# bottlenoselabs.DnaEngine

DNA Engine: what games are made of, on top of [bottlenoselabs.SDL](https://www.nuget.org/packages/bottlenoselabs.SDL) and [bottlenoselabs.SDL.Ttf](https://www.nuget.org/packages/bottlenoselabs.SDL.Ttf), which this package depends on. Games that use `bottlenoselabs.Sdk.GameApp` already have it.

| Namespace | What it's for |
| --- | --- |
| `bottlenoselabs.DnaEngine` | [Windows, input, audio and the GPU](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine/README.md), the application, its assets and its [commands](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#commands-and-the-developer-menu) |
| `bottlenoselabs.DnaEngine.Text` | [Text](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Text/README.md), sharp at any size and angle, from fonts that Assetyard cooks, and [texts in the player's language](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Text/README.md#texts-in-the-players-language) |
| `bottlenoselabs.DnaEngine.UI` | [User interfaces](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.UI/README.md), on the screen or in the world, and the developer menu |
| `bottlenoselabs.DnaEngine.Models` | [3D models](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md) from `.glb` files (binary glTF), with their textures, skeletons, shape keys and animations |
| `bottlenoselabs.DnaEngine.ImGui`, `bottlenoselabs.ImGui` | [Your own tools](https://github.com/bottlenoselabs/sdk/blob/main/docs/game-tools.md#your-own-tools) over the game, with [Dear ImGui](https://github.com/ocornut/imgui) |
| `bottlenoselabs.DnaEngine.Testing` | [Tests that play the game](https://github.com/bottlenoselabs/sdk/blob/main/docs/testing-games.md), with input and screenshots, without showing a window |

The editor is in its own package, [bottlenoselabs.DnaEngine.Editor](https://www.nuget.org/packages/bottlenoselabs.DnaEngine.Editor).

A published game only has the C# it uses, because NativeAOT leaves out the rest. ImGui's native library, for Windows, macOS and Linux (x64 and Arm64), is left out of Release builds, unless the project sets `IsEnabledImGui` to `true`. So are the game's developer commands, those with `[DeveloperCommand]`, and the developer menu, unless it sets `IsEnabledImGui` or `IsEnabledDeveloperCommands` to `true`, and the engine's checks of how the game uses it, such as of its jobs, unless it sets `IsEnabledChecks` to `true`.

MIT license, in `LICENSE`. Dear ImGui is MIT too, in `ImGui-LICENSE.txt`. The plural rules that Assetyard cooks into games' texts come from CLDR, under the Unicode License, in `Unicode-LICENSE.txt`. See [what to include when you ship a game](https://github.com/bottlenoselabs/sdk/blob/main/docs/licenses.md#shipping-a-game).

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
