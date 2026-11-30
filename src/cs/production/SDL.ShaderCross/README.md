# bottlenoselabs.SDL.ShaderCross

The [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross) command line tool, which compiles HLSL shaders to the formats [SDL](https://github.com/libsdl-org/SDL)'s GPU API needs: SPIR-V (Vulkan), MSL (Metal) and DXIL (Direct3D 12), plus a JSON file with each shader's resource counts.

| Platform | Folder |
| --- | --- |
| Windows x64, Arm64 | `tools/win-x64/`, `tools/win-arm64/` |
| macOS, Apple Silicon and Intel (macOS 15 or later) | `tools/osx/` |
| Linux x64, Arm64 (glibc 2.35 or later) | `tools/linux-x64/`, `tools/linux-arm64/` |

Each folder has the `shadercross` tool and the libraries it loads.

It's a build tool: `bottlenoselabs.Sdk.GameApp` uses it to compile a game's shaders when the game builds, and it's never part of a published game. A project that references the package gets `SdlShaderCrossPath`, the path of this computer's tool. Run the `SdlShaderCrossPrepare` target before using it.

Licenses, included in each folder's `licenses/`: SDL_shadercross and SDL are under the zlib license, SPIRV-Cross under Apache 2.0, and DirectXShaderCompiler under LLVM's University of Illinois/NCSA license.

Built by [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
