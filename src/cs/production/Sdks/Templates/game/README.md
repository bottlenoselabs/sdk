# MyGame

A C# game on [`bottlenoselabs.Sdk.GameApp`](https://github.com/bottlenoselabs/sdk).

## Develop

```bash
dotnet run --project ./src/cs/MyGame
```

A window opens with a square bouncing around; press Escape or close the window to quit. The game is in `src/cs/MyGame/Game.cs`. The square is an entity, with its components in `src/cs/MyGame/Components/` and its systems in `src/cs/MyGame/Systems/`, one in each file; see [entities](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#entities).

The game uses DNA Engine, on top of [SDL](https://github.com/libsdl-org/SDL), in the `bottlenoselabs.DnaEngine` package, which the SDK adds: see [Games](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#the-engine). It also has text, user interfaces, 3D models, tools to show over the game, and tests that play it.

Debug builds use the JIT for fast iteration.

## Assets

Put the files you edit, such as shaders, images and sounds, in `src/cs/MyGame/Assets/Raw/`. [Assetyard](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#assets), pinned in `.config/dotnet-tools.json`, cooks them into `Assets/Cooked/`, which the game loads:

```bash
dotnet tool restore         # once, after cloning
dotnet assetyard cook       # cook every asset
dotnet assetyard watch      # or: cook each asset again when you save it, while the game runs
```

While `dotnet assetyard watch` runs, a Debug build of the game reloads assets as they're cooked again: edit a shader and see it in the running game. `Assets/Cooked/` is in `.gitignore`; CI cooks the assets before building.

`.gitattributes` has the extensions of files that aren't text, such as `.png` and `.wav`, and `.dnainput` for recordings of what a player did. When you add an asset with another extension, add it there.

## Publish

```bash
dotnet publish ./src/cs/MyGame --runtime osx-arm64
```

Release builds are compiled to native code with NativeAOT, with no debug symbols in the published folder. Publishing makes the platform's app format: `MyGame.exe` on Windows, `MyGame.app` on macOS, and `MyGame.AppDir` on Linux, which CI turns into one `MyGame.AppImage` file. Put a square `icon.png` (1024×1024 or larger) next to `MyGame.csproj` to use your own icon.

The published game has the license texts of what's in it, in a `Licenses` folder. Put those of fonts, sounds and other files you didn't make in `src/cs/MyGame/Licenses/`.

On every push, CI publishes the game for Windows, macOS and Linux and uploads each build as an artifact.
