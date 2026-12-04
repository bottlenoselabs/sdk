# bottlenoselabs.SDL

C# for [SDL 3](https://github.com/libsdl-org/SDL), in two layers:

- **The idiomatic API ("safe" API)** in the `bottlenoselabs.SDL` namespace: windows, input, 2D rendering, and the SDL GPU API.
- **The bindings ("unsafe" API)** in the static class `bottlenoselabs.SDL.Interop`, 1:1 with SDL's C API and generated from SDL's headers. Use them for anything the idiomatic API doesn't cover:

  ```csharp
  using static bottlenoselabs.SDL.Interop;

  SDL_Init(SDL_INIT_VIDEO);
  ```

  `Interop` is a class, not a namespace, so it needs `using static`. The helper types the bindings use, such as `CBool` and `CString`, are in the namespace `bottlenoselabs.SDL.Runtime`.

The native SDL library comes from the `bottlenoselabs.SDL.Native` package, which this package depends on.

## Shaders from cooked assets, with hot reload

[Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) cooks an HLSL file with all the stages of a shader into one `.shader` file. Load its stages by its path in the cooked assets, without the extension:

```csharp
device.TryLoadGraphicsShader("Shaders/Sprite", GpuGraphicsShaderStage.Vertex, out var vertexShader);
device.TryLoadGraphicsShader("Shaders/Sprite", GpuGraphicsShaderStage.Fragment, out var fragmentShader);
```

The file has the code for Vulkan, Metal and Direct3D 12, and the resource counts SDL needs. `TryLoadComputeShader` does the same for compute shaders. Use Assetyard in the same version as this package.

When the uniform data that the game pushes doesn't have the size of the shader's `cbuffer`, an error says which one, at the first draw. It only compares sizes: two fields in the wrong order aren't found.

A library that has its `.shader` files in its assembly can give their contents to `TryCreateGraphicsShader`.

The cooked assets are in `Application.Assets.Directory`: the `Assets` folder next to the game, or `ApplicationOptions.AssetsDirectory`. With hot reload on (`ApplicationOptions.IsEnabledAssetHotReload`, or by default when a Debug build of a game reads the project's `Assets/Cooked` folder), a shader cooked again while the game runs, for example by `assetyard watch`, is reloaded at the start of the next frame, all its stages together, and the pipelines created with it are created again. Code that holds a `GpuGraphicsPipeline` keeps the same object and draws with the new shader. If the new shader or pipeline fails, the old one stays in use and the error is logged. Override `Application.OnAssetChanged` to reload other kinds of assets, or handle `Assets.Changed` in a library that loads them.

For 3D models, use [bottlenoselabs.SDL.Models3D.Gltf](https://www.nuget.org/packages/bottlenoselabs.SDL.Models3D.Gltf).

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

Fields can be `float`, `int`, `uint`, `Vector2`, `Vector3`, `Vector4`, `Rgba8U` or `Rgba32F`. Other field types, auto-properties and structs that aren't `partial` are compile errors (`BLSDL0001` to `BLSDL0005`).

## Logging

Logging goes through `Microsoft.Extensions.Logging`. Nothing is logged unless you set `ApplicationOptions.LoggerFactory`, for example to a console logger from the `Microsoft.Extensions.Logging.Console` package.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
