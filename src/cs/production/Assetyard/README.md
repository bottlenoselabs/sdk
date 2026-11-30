# bottlenoselabs.Assetyard

Cooks a game's assets: from the files you edit, in `Assets/Raw`, to the files the game loads, in `Assets/Cooked`. Once, or each time you save one while the game runs. Shaders are the first kind of asset; files with nothing to cook are copied as they are.

## Install

As a local tool in your game's repository:

```bash
dotnet new tool-manifest     # once per repository
dotnet tool install bottlenoselabs.Assetyard
```

## Use

```bash
dotnet assetyard cook     # cook every asset once, for example before dotnet publish
dotnet assetyard watch    # cook every asset, then each one again when you save it, until Ctrl+C
```

Put the files you edit in `Assets/Raw/`, next to your game's `.csproj`. They're cooked into `Assets/Cooked/`, with the same folders and file names. Commit `Assets/Raw`, and add `Assets/Cooked/` to `.gitignore`. Run it from the repository's root or the project's folder: it cooks every `Assets/Raw` it finds.

## Shaders

Name HLSL shaders after their stage: `Sprite.vert.hlsl`, `Sprite.frag.hlsl` or `Particles.comp.hlsl`. Each is cooked to the formats [SDL](https://github.com/libsdl-org/SDL)'s GPU API needs, next to each other in `Assets/Cooked`:

| File | For |
| --- | --- |
| `Sprite.frag.spv` | Vulkan (SPIR-V) |
| `Sprite.frag.msl` | Metal |
| `Sprite.frag.dxil` | Direct3D 12 |
| `Sprite.frag.json` | The resource counts SDL needs to create the shader |

Other `.hlsl` and `.hlsli` files can be shared with `#include`, by a path relative to the shader. They aren't cooked themselves, and changing one cooks every shader in its `Assets/Raw` again.

A shader that doesn't compile prints the compiler's error with its file and line, and keeps its previous cooked files.

## Platforms

Windows, macOS and Linux, x64 and Arm64. `dotnet tool install` downloads only your platform's package, which carries [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross) to compile shaders.

Licenses: Assetyard is MIT. SDL_shadercross and SDL are zlib, SPIRV-Cross is Apache 2.0, and DirectXShaderCompiler is LLVM's University of Illinois/NCSA license. Each is included in the tool's `shadercross/licenses/` folder.

Built by [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
