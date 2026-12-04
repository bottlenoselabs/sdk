# bottlenoselabs.Assetyard

Cooks a game's assets: from the files you edit, in `Assets/Raw`, to the files the game loads, in `Assets/Cooked`. Once, or each time you save one while the game runs. It cooks shaders and 3D models; files with nothing to cook are copied as they are.

## Install

On your computer, to run it as `assetyard`:

```bash
dotnet tool install --global bottlenoselabs.Assetyard
```

In a game's repository, to pin the version the game uses, for a fresh clone and CI:

```bash
dotnet new tool-manifest     # once per repository
dotnet tool install bottlenoselabs.Assetyard
dotnet tool restore          # on a fresh clone or in CI
```

A repository's pinned version runs as `dotnet assetyard`.

## Use

```bash
assetyard cook     # cook every asset once, for example before dotnet publish
assetyard watch    # cook every asset, then each one again when you save it, until Ctrl+C
```

Only one `assetyard watch` can run for a project at a time. A program can run `assetyard watch --json`, which writes a line of JSON for each thing that happens; `assetyard --help` has the details.

Put the files you edit in `Assets/Raw/`, next to your game's `.csproj`. They're cooked into `Assets/Cooked/`, with the same folders and file names. Commit `Assets/Raw`, and add `**/Assets/Cooked/` to `.gitignore` (with `**/`, so it matches in a project's folder, not only at the repository's root). Run it from the repository's root or the project's folder: it cooks every `Assets/Raw` it finds.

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

## Models

Make 3D models with [Blender](https://www.blender.org), in either of two ways. Both are cooked to a `.glb` file (binary glTF), with the meshes, materials, textures, skeletons and animations:

| File | What it is | Cooked to |
| --- | --- | --- |
| `Crate.blend` | A model you make in Blender | `Crate.glb` |
| `Tree.model.cs` | A C# script that describes a model, which Blender then makes | `Tree.glb` |

A script is a [single-file C# app](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps) that uses the package [`bottlenoselabs.Assetyard.Models3D.Blender`](https://www.nuget.org/packages/bottlenoselabs.Assetyard.Models3D.Blender), in the same version as Assetyard:

```csharp
#:package bottlenoselabs.Assetyard.Models3D.Blender@<version>

using System.Numerics;
using bottlenoselabs.Assetyard.Models3D.Blender;

var model = new Model();
var wood = new Material("Wood", new Vector3(0.45f, 0.26f, 0.12f));
var crate = model.AddMesh("Crate", Mesh.CreateBox(Vector3.One), wood);
crate.Modifiers.Add(new BevelModifier { Width = 0.02f });
model.Save();
```

Scripts can share code: put it in other `.cs` files, which aren't cooked themselves, and include them with `#:include Palette.cs`, by a path relative to the script. Changing one while watching cooks every script in its `Assets/Raw` again. [The scripts Assetyard is tested with](https://github.com/bottlenoselabs/sdk/tree/main/src/cs/tests/Assetyard/Models) make a crate, textured props, a see-through jelly that changes shape, a house on a hilly ground, a tree and an animated character.

- `bottlenoselabs.Sdk.GameApp` leaves the C# in `Assets/Raw` out of the game. With another SDK, add `<Compile Remove="Assets/Raw/**/*" />` to the project.
- Scripts can put `.png` and `.jpg` images on a model, by a path relative to the script. The `.glb` file contains the images it uses. Saving one while watching cooks the scripts that use it again.
- Modifiers are applied, also when there are shape keys.
- Scripts run with your permissions, so only cook those you trust. Python inside `.blend` files that needs Blender's "Auto Run Python Scripts" doesn't run.
- Use a fixed seed for random numbers, so a script makes the same model each time.

In `.blend` files:

- Modifiers are applied, except in a file that has shape keys: applying them would drop the shape keys.
- Objects disabled in renders are left out, such as the cutter of a boolean modifier. So are cameras and lights.
- Vertex colors are included when the material uses them, with a Color Attribute node.
- When a texture or library that the file links to changes, save the `.blend` file again, or run `assetyard cook`.

A script that fails prints the error with its file and line, and keeps its previous cooked file.

Assetyard doesn't include Blender. It looks for it in `PATH`, then in the usual folder on macOS and Windows; set the `ASSETYARD_BLENDER` environment variable to the path of another one. Only cooking models needs it, and that includes CI: install Blender there before assets are cooked.

To load a cooked model in a game that uses SDL, use [`bottlenoselabs.SDL.Models3D.Gltf`](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/GameEngine/SDL.Models3D.Gltf/README.md), from the [bottlenoselabs.GameEngine](https://www.nuget.org/packages/bottlenoselabs.GameEngine) package.

## Platforms

Windows, macOS and Linux, x64 and Arm64. `dotnet tool install` downloads only your platform's package, which carries [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross) to compile shaders.

Licenses: Assetyard is MIT. SDL_shadercross and SDL are zlib, SPIRV-Cross is Apache 2.0, and DirectXShaderCompiler is LLVM's University of Illinois/NCSA license. Their texts are in the tool's `shadercross/licenses/` folder. The shaders and models you cook are yours: none of these licenses apply to them.

Built by [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
