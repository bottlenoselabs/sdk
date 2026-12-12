# DNA Engine

The core of DNA Engine, in the `bottlenoselabs.DnaEngine` namespace: windows, input, audio, 2D rendering, the GPU, assets, [memory](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#memory), [jobs](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#jobs) and [entities](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#entities), on top of [SDL 3](https://github.com/libsdl-org/SDL). It's in the [bottlenoselabs.DnaEngine](https://www.nuget.org/packages/bottlenoselabs.DnaEngine) package, which games that use `bottlenoselabs.Sdk.GameApp` already have.

For anything the engine doesn't cover, use SDL's bindings ("unsafe" API) in the [bottlenoselabs.SDL](https://www.nuget.org/packages/bottlenoselabs.SDL) package, which the engine depends on. They're the static class `bottlenoselabs.SDL.Interop`, 1:1 with SDL's C API and generated from SDL's headers:

```csharp
using static bottlenoselabs.SDL.Interop;

SDL_Init(SDL_INIT_VIDEO);
```

`Interop` is a class, not a namespace, so it needs `using static`. The bindings have SDL's own types, such as `SDL_Color`, and the helper types that C needs, such as `CBool` and `CString`, in the namespace `bottlenoselabs.Bindings.Runtime`. The native SDL library comes from the `bottlenoselabs.SDL.Native` package, which the bindings depend on.

## Shaders from cooked assets, with hot reload

[Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) cooks an HLSL file with all the stages of a shader into one `.shader` file. Load its stages by its path in the cooked assets, without the extension:

```csharp
if (!device.LoadGraphicsShader("Shaders/Sprite", GpuGraphicsShaderStage.Vertex).TryGetValue(out var vertexShader) ||
    !device.LoadGraphicsShader("Shaders/Sprite", GpuGraphicsShaderStage.Fragment).TryGetValue(out var fragmentShader))
{
    return;
}
```

Each gives a [result](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#results): the shader, or an error that says why, such as for a file that isn't cooked. The file has the code for Vulkan, Metal and Direct3D 12, and the resource counts SDL needs. `LoadComputeShader` does the same for compute shaders. Use Assetyard in the same version as the engine.

When the uniform data that the game pushes doesn't have the size of the shader's `cbuffer`, an error says which one, at the first draw. It only compares sizes: two fields in the wrong order aren't found.

A library that has its `.shader` files in its assembly can give their contents to `CreateGraphicsShader`.

The cooked assets are in `Application.Assets.Directory`: the `Assets` folder next to the game, or `ApplicationOptions.AssetsDirectory`. With hot reload on (`ApplicationOptions.IsEnabledAssetHotReload`, or by default when a Debug build of a game reads the project's `Assets/Cooked` folder), a shader cooked again while the game runs, for example by `assetyard watch`, is reloaded at the start of the next frame, all its stages together, and the pipelines created with it are created again. Code that holds a `GpuGraphicsPipeline` keeps the same object and draws with the new shader. A texture loaded with `LoadTexture` or `LoadTextureAsJob` is reloaded in the same `GpuTexture`. If the new shader, pipeline or texture fails, the old one stays in use and the error is logged. Override `Application.OnAssetChanged` to reload other kinds of assets, or handle `Assets.Changed` in a library that loads them.

For 3D models, use [DnaEngine.Models3D.Gltf](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md).

## Textures from cooked assets

Assetyard cooks an image with settings into a `.texture` file, with its mipmaps, and usually [compressed](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/Assetyard/Assetyard.Tool/README.md#textures) for the GPU. Load it by its path in the cooked assets, without the extension:

```csharp
var textureResult = device.LoadTexture("Textures/Rock");
```

It's an error when the file is missing or damaged, which says why. To load it without holding up frames, use `LoadTextureAsJob`, as [Loading as a job](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#loading-as-a-job) shows.

A GPU that can't read its compressed format, such as many phones', gets it decompressed, which takes more of its memory; the log says so once for each format. A normal map's texture has only X and Y, in red and green, so a shader works out Z from them. A library that has its `.texture` files in its assembly can read their contents with `Assets.ReadCookedTexture`, create the texture with `CreateTexture`, and copy it to the GPU with an [upload job](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#uploading-as-a-job).

## Vertex types

Describe a vertex with a `partial` struct and `[GpuVertex]`. At compile time, the package's source generator makes it implement `IGpuVertex`: one vertex element per field, in order, so the first field is shader location 0 (`TEXCOORD0` in HLSL). `SetVertexAttributes` reads that layout, with no reflection, so it works with NativeAOT:

```csharp
[GpuVertex]
internal partial struct Vertex
{
    public Vector3 Position;   // location 0, float3
    public Rgba8U Color;       // location 1, 4 bytes read as 0 to 1
}

pipelineOptions.SetVertexAttributes<Vertex>();
pipelineOptions.SetVertexBufferDescription<Vertex>();
```

Fields can be `float`, `int`, `uint`, `Vector2`, `Vector3`, `Vector4`, `Rgba8U` or `Rgba32F`. Other field types, auto-properties and structs that aren't `partial` are compile errors (`BLDNA0001` to `BLDNA0005`).

## Commands

A method or a property becomes a command with `[DeveloperCommand]`, or with `[GameCommand]` for one that players have too, in a `partial` class. The package's source generator writes the code that runs it, with no reflection, so it works with NativeAOT. The developer menu's console runs commands, and so do `--command` on the command line and tests:

```csharp
internal sealed partial class Game : Application
{
    [DeveloperCommand("Hurts the player, and says their health", Minimum = 0)]
    private int Hurt(int damage) => _player.Hurt(damage);

    [DeveloperCommand("How fast the game runs: 1 is normal", Minimum = 0, Maximum = 4, Step = 0.25)]
    private float Speed { get; set; } = 1;
}
```

`Application.Commands` has the application's own, and those that other objects add with `Commands.Add`. `RunCommand` runs a line, such as `speed 0.5`, logs it, and gives a `CommandResult`: what the command said, or a `CommandProblem` that says why it didn't run, with the command, parameter and argument that it's about. Builds for players leave out developer commands: see [commands and the developer menu](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#commands-and-the-developer-menu). A member that can't be a command, such as one in a class that isn't `partial`, is a compile error (`BLDNA0006` to `BLDNA0013`).

## Logging

Logging goes through `Microsoft.Extensions.Logging`. What's logged goes to a [log file](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#log-files) for each run, with what the application runs on and the exception that ends it. When an exception ends it, a dialog says so, with a button that shows the log file. To see it while the application runs too, set `ApplicationOptions.LoggerFactory`, for example to a console logger from the `Microsoft.Extensions.Logging.Console` package. `Application.LogHistory` has the newest messages, as the developer menu's console shows them.

To see a play test again as the player played it, the application can also [record what the player does](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md#recording-what-the-player-does), next to its log file, and replay it.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
