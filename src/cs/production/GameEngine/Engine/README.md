# bottlenoselabs.GameEngine

What games are made of, on top of [bottlenoselabs.SDL](https://www.nuget.org/packages/bottlenoselabs.SDL), which this package depends on. Games that use `bottlenoselabs.Sdk.GameApp` already have it.

| Namespace | What it's for |
| --- | --- |
| `bottlenoselabs.SDL.Models3D.Gltf` | [Load 3D models](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/GameEngine/SDL.Models3D.Gltf/README.md) from `.glb` files (binary glTF), with their textures, skeletons, shape keys and animations, and draw them with SDL's GPU API |
| `bottlenoselabs.GameEngine.Editor` | [An editor](https://github.com/bottlenoselabs/sdk/blob/main/docs/game-tools.md#the-editor) shown over the game while it runs, for its assets and models |
| `bottlenoselabs.SDL.ImGui`, `bottlenoselabs.ImGui` | [Your own tools](https://github.com/bottlenoselabs/sdk/blob/main/docs/game-tools.md#your-own-tools) over the game, with [Dear ImGui](https://github.com/ocornut/imgui) |
| `bottlenoselabs.SDL.Testing` | [Tests that play the game](https://github.com/bottlenoselabs/sdk/blob/main/docs/testing-games.md), with input and screenshots, without showing a window |

A published game only has the C# it uses, because NativeAOT leaves out the rest. ImGui's native library, for Windows, macOS and Linux (x64 and Arm64), is left out of Release builds, unless the project sets `IsEnabledImGui` to `true`.

MIT license, in `LICENSE`. Dear ImGui is MIT too, in `ImGui-LICENSE.txt`. See [what to include when you ship a game](https://github.com/bottlenoselabs/sdk/blob/main/docs/licenses.md#shipping-a-game).

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
