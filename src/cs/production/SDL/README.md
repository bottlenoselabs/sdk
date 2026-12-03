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

[Assetyard](https://www.nuget.org/packages/bottlenoselabs.Assetyard) cooks HLSL shaders into the formats SDL's GPU API needs. Load one by its path in the cooked assets, without an extension:

```csharp
device.TryLoadGraphicsShader("Shaders/Sprite.vert", out var vertexShader);
device.TryLoadGraphicsShader("Shaders/Sprite.frag", out var fragmentShader);
```

It picks the format for the GPU driver (`.msl` for Metal, `.dxil` for Direct3D 12, `.spv` for Vulkan), and reads the resource counts from the shader's `.json`. `TryLoadComputeShader` does the same for compute shaders.

The cooked assets are in `Application.Assets.Directory`: the `Assets` folder next to the game, or `ApplicationOptions.AssetsDirectory`. With hot reload on (`ApplicationOptions.IsEnabledAssetHotReload`, or by default when a Debug build of a game reads the project's `Assets/Cooked` folder), a shader cooked again while the game runs, for example by `assetyard watch`, is reloaded at the start of the next frame, and the pipelines created with it are created again. Code that holds a `GpuGraphicsPipeline` keeps the same object and draws with the new shader. If the new shader or pipeline fails, the old one stays in use and the error is logged. Models are reloaded too (see below). Override `Application.OnAssetChanged` to reload other kinds of assets.

## 3D models

Load a `.glb` file (binary glTF), such as Assetyard cooks from a Blender file or a C# script, by its path in the cooked assets:

```csharp
device.TryLoadModel("Models/Crate.glb", out var model);

// The pipeline reads the model's vertices: position, normal, UV and color, as TEXCOORD0 to TEXCOORD3 in HLSL
pipelineOptions.SetVertexAttributes<GpuModelVertex>();
pipelineOptions.SetVertexBufferDescription<GpuModelVertex>();
pipelineOptions.RasterizerState.FrontFace = GpuGraphicsPipelineFrontFace.CounterClockwise;

// Each frame
renderPass.BindPipeline(pipeline);
renderPass.BindModel(model);
foreach (var part in model.Parts)
{
    // Your own uniforms, for example from part.Transform and part.Material.BaseColor
    commandBuffer.PushVertexShaderUniformData(new VertexUniforms(part.Transform * viewProjection));
    renderPass.DrawModelPart(part);
}
```

A part is one material of one object in the model. The shaders and the lighting are yours. Y is up, as in glTF. With hot reload on, a model cooked again is replaced in the same `GpuModel`, so read `model.Parts` each frame instead of keeping the parts.

Textures, skeletons and animations aren't loaded. A model that has them is drawn at rest, in its materials' plain colors, and a warning is logged. Files with compressed meshes (Draco, meshopt) or data in separate files fail to load.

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
