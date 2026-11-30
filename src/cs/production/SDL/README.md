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

The cooked assets are in `Application.Assets.Directory`: the `Assets` folder next to the game, or `ApplicationOptions.AssetsDirectory`. With hot reload on (`ApplicationOptions.IsEnabledAssetHotReload`, or by default when a Debug build of a game reads the project's `Assets/Cooked` folder), a shader cooked again while the game runs, for example by `assetyard watch`, is reloaded at the start of the next frame, and the pipelines created with it are created again. Code that holds a `GpuGraphicsPipeline` keeps the same object and draws with the new shader. If the new shader or pipeline fails, the old one stays in use and the error is logged. Override `Application.OnAssetChanged` to reload other kinds of assets.

## Logging

Logging goes through `Microsoft.Extensions.Logging`. Nothing is logged unless you set `ApplicationOptions.LoggerFactory`, for example to a console logger from the `Microsoft.Extensions.Logging.Console` package.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
