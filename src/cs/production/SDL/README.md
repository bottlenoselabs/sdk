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

Logging goes through `Microsoft.Extensions.Logging`. Nothing is logged unless you set `ApplicationOptions.LoggerFactory`, for example to a console logger from the `Microsoft.Extensions.Logging.Console` package.

Part of [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
