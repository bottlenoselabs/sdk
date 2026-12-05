# bottlenoselabs.SDL.ShaderCross.Native

The native [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross) library, which compiles HLSL or SPIR-V shaders to the formats [SDL](https://github.com/libsdl-org/SDL)'s GPU API needs while an app runs: SPIR-V (Vulkan), MSL (Metal) and DXIL (Direct3D 12). It comes with the libraries it loads: DirectXShaderCompiler (`dxcompiler`, `dxil`) and SPIRV-Cross.

| Platform | Folder |
| --- | --- |
| Windows x64, Arm64 | `runtimes/win-x64/native/`, `runtimes/win-arm64/native/` |
| macOS, Apple Silicon and Intel (macOS 15 or later) | `runtimes/osx-arm64/native/`, `runtimes/osx-x64/native/` |
| Linux x64, Arm64 (glibc 2.35 or later) | `runtimes/linux-x64/native/`, `runtimes/linux-arm64/native/` |

.NET picks the right folder for the platform your app runs on, or is published for. Load it with `[LibraryImport("SDL3_shadercross")]`, and call `SDL_ShaderCross_Init` first.

SDL itself comes from the `bottlenoselabs.SDL.Native` package, which this one depends on: SDL_shadercross loads the same SDL library as the rest of your app, so there's only one.

To compile shaders before an app runs instead, for example as part of a game's assets, use the `bottlenoselabs.Assetyard` tool.

Licenses, in `licenses/`: SDL_shadercross is under the zlib license, SPIRV-Cross under Apache 2.0, and DirectXShaderCompiler under LLVM's University of Illinois/NCSA license. DirectXShaderCompiler contains SPIRV-Tools (Apache 2.0), SPIRV-Headers and DirectX-Headers (MIT).

Built by [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
