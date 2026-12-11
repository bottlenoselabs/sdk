# bottlenoselabs.Assetyard

Cooks a game's assets: from the files you edit, in `Assets/Raw`, to the files the game loads, in `Assets/Cooked`. Once, or each time you save one while the game runs. It cooks shaders, 3D models, fonts, textures and texts in each language; files with nothing to cook are copied as they are.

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

Put the files you edit in `Assets/Raw/`, next to your game's `.csproj`. They're cooked into `Assets/Cooked/`, with the same folders and names. Commit `Assets/Raw`, and add `**/Assets/Cooked/` to `.gitignore` (with `**/`, so it matches in a project's folder, not only at the repository's root). Run it from the repository's root or the project's folder: it cooks every `Assets/Raw` it finds.

## Shaders

Write a shader as one HLSL file, with a function for each of its stages. It's cooked to one file, so `Sprite.hlsl` becomes `Sprite.shader`:

```hlsl
cbuffer VertexUniforms : register(b0, space1)
{
    float4x4 ViewProjection;
};

Texture2D Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

// From the vertex shader to the fragment shader
struct Varyings
{
    float2 TexCoord : TEXCOORD0;
    float4 Position : SV_Position;
};

Varyings VertexMain(float3 position : TEXCOORD0, float2 texCoord : TEXCOORD1)
{
    Varyings output;
    output.TexCoord = texCoord;
    output.Position = mul(ViewProjection, float4(position, 1.0f));
    return output;
}

float4 FragmentMain(Varyings input) : SV_Target0
{
    return Texture.Sample(Sampler, input.TexCoord);
}
```

- The functions are `VertexMain`, `FragmentMain` and `ComputeMain`. A shader needs at least one, in the file itself and not in an include.
- [SDL](https://github.com/libsdl-org/SDL)'s GPU API decides [which `space` each resource is in](https://wiki.libsdl.org/SDL3/SDL_CreateGPUShader). Each stage only gets the resources it uses.
- Shaders can share code in `.hlsli` files, with `#include` and a path relative to the shader. Changing one while watching cooks every shader in its `Assets/Raw` again.
- A shader that doesn't compile prints the compiler's error with its file and line, and keeps its previous cooked file.

A `.shader` file has the code of each stage for Vulkan (SPIR-V), Metal (MSL) and Direct3D 12 (DXIL), the resource counts SDL needs, and the sizes of the uniform buffers. Games load it with [`bottlenoselabs.SDL`](https://www.nuget.org/packages/bottlenoselabs.SDL): use Assetyard and the game engine in the same version. To look at the code, write it to files:

```bash
assetyard extract Assets/Cooked/Shaders/Sprite.shader extracted     # Sprite.vert.msl, Sprite.frag.msl, Sprite.vert.spv, ...
```

### Shaders in C# (experimental)

A shader can also be a C# file, so `Glow.shader.cs` becomes `Glow.shader`. It uses .NET's own vectors, and can share the struct of its uniform data with the game. It has what simple shaders need, also compute shaders. Your editor shows what's wrong in it while you write, and what could be easier to read. [`bottlenoselabs.Assetyard.Shaders`](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/Assetyard/Assetyard.Shaders/README.md) explains how to write one.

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
- Scripts can put `.png` and `.jpg` images on a model, by a path relative to the script. The `.glb` file contains the images it uses, as [textures](#textures): each compressed for what its materials use it for, except those that a material shows sharp, with the nearest pixel, as compression blurs pixel art. Saving one while watching cooks the scripts that use it again.
- Modifiers are applied, also when there are shape keys.
- Scripts run with your permissions, so only cook those you trust. Python inside `.blend` files that needs Blender's "Auto Run Python Scripts" doesn't run.
- Use a fixed seed for random numbers, so a script makes the same model each time.

In `.blend` files:

- Modifiers are applied, except in a file that has shape keys: applying them would drop the shape keys.
- Objects disabled in renders are left out, such as the cutter of a boolean modifier. So are cameras and lights.
- Vertex colors are included when the material uses them, with a Color Attribute node.
- When a texture or library that the file links to changes, save the `.blend` file again, or run `assetyard cook`.

A script that fails prints the error with its file and line, and keeps its previous cooked file.

After Blender, Assetyard makes the meshes ready for the GPU, with [meshoptimizer](https://github.com/zeux/meshoptimizer): vertices that are the same are merged, and the triangles and vertices are ordered for the GPU's caches. Parts with many triangles get [levels of detail](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md#levels-of-detail): the same part with about half the triangles, a quarter, and so on, to draw it with when it's far away. The meshes and animations are compressed, with the glTF extensions `KHR_meshopt_compression` and `KHR_mesh_quantization`, as precisely as realistic models need: positions to 0.03 millimeters or less within a meter of the model's origin. Other programs that read glTF with those extensions read them too, such as Blender.

Assetyard doesn't include Blender. It looks for it in `PATH`, then in the usual folder on macOS and Windows; set the `ASSETYARD_BLENDER` environment variable to the path of another one. Only cooking models needs it, and that includes CI: install Blender there before assets are cooked.

To load a cooked model in a game, use [`DnaEngine.Models3D.Gltf`](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md), from the [bottlenoselabs.DnaEngine](https://www.nuget.org/packages/bottlenoselabs.DnaEngine) package.

## Fonts

Put `.ttf` and `.otf` fonts in `Assets/Raw`, so `Fonts/Title.ttf` becomes `Fonts/Title.font`. A cooked font has the font itself, its glyphs as multi-channel signed distance fields ([MSDF](https://github.com/Chlumsky/msdfgen)): images that stay sharp at any size, also on surfaces in 3D, which characters those glyphs are for, so a game can ask whether it can draw one, and how high the font's capitals and lowercase letters are, to line texts up by. Games draw them with [`DnaEngine.Text`](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Text/README.md): use Assetyard and it in the same version.

It has the glyphs of English and most languages of Western Europe: Unicode's Basic Latin and Latin-1 Supplement, those that the font has. To add more, put them in a file named after the font with `.json` added, here `Fonts/Title.ttf.json`:

```json
{ "characters": "ĀāĂăĄą€→" }
```

- Assetyard says which of those the font doesn't have.
- It also cooks the glyphs that the font puts in place of those characters, so texts look as the font's designer meant: ligatures such as "fi", the forms of a letter that depend on the letters around it, as in Arabic, and the like. These are the OpenType features that are on unless a text turns them off, which is how SDL_ttf draws texts. Features that a text has to turn on, such as stylistic sets, aren't cooked.
- Glyphs are drawn with sharp corners, except where a glyph's outlines overlap, as they often do in variable fonts: there, the corners would have flaws. Assetyard rounds that glyph's corners instead, and says which glyphs it did that for. A font editor can merge the outlines, such as FontForge's **Element > Overlap > Remove Overlap**.
- Font collections (`.ttc`) aren't cooked: save each font in its own file.
- It has the characters of the game's [texts](#texts) too, in every language. To leave a language's texts out of a font, such as a font for Latin letters in a game also in Japanese, list those it's for, `"texts": ["en", "fr"]`, or leave them all out with `"texts": false`. Assetyard says which characters of the texts a font doesn't have, and in which languages.

The cooked file has the font in it, so ship the font's license with your game.

## Texts

Put a game's texts in `Assets/Raw/Texts/`, in a JSON file for each language, and name the first language, which the others translate, in `Texts/settings.json`. [`DnaEngine.Text`'s readme](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine.Text/README.md#texts-in-the-players-language) says how to write them and show them in a game. Each language is cooked into one file, `Texts/fr.json` into `Texts/fr.texts`, with the plural rules of [CLDR](https://cldr.unicode.org) for that language, and `Texts/languages.texts` lists them.

A game shows a text in the first language where a translation lacks it or has a mistake in it, and Assetyard says so:

- A text that a translation doesn't have, or one that the first language doesn't have, which the game can't show.
- A mistake in a text, such as a brace that isn't closed, or a value that the first language doesn't have, or has as a number where the translation has it as a text.
- A plural case that never applies in the language, such as `few` in English, and one that the language needs but the text doesn't have, so `other` shows in its place. Cases needed only for numbers from 1,000 up, such as `many` in French for millions, don't count.

Saving a texts file while `assetyard watch` runs cooks its language again, and the fonts that use its characters.

## Textures

GPUs read compressed textures as they are, in a quarter of the memory of the image or less, so they load faster and draw faster. Give an image settings, in a file named after it with `.json` added, and it's cooked into one: `Textures/Rock.png` with `Textures/Rock.png.json` becomes `Textures/Rock.texture`, with its mipmaps, the smaller images that GPUs use for what's far away. Images without settings are copied as they are, for what loads images, such as a cursor.

```json
{ "kind": "normal" }
```

Each setting is optional: `{}` is a color image, compressed, with mipmaps.

- `"kind"` is what the image holds:
  - `"color"`: colors in sRGB, and opacity. Compressed to BC7. Mipmaps average the colors as light, and those of what can't be seen don't count, so what's around a cutout, such as a leaf, doesn't bleed into it.
  - `"data"`: other values from 0 to 1, such as roughness and metallic. Compressed to BC7.
  - `"normal"`: a normal map, with X in red and Y in green. Compressed to BC5, which has only those two: a shader works out Z, as `sqrt(saturate(1 - dot(xy, xy)))`. Mipmaps average the directions.
  - `"gray"`: one value, in red, such as occlusion or a height. Compressed to BC4.
- `"compressed": false` keeps the pixels as they are, with the channels of the kind, for pixel art and other images that compression would blur. Compressing an image needs a width and height that are multiples of 4.
- `"mipmaps": false` leaves the mipmaps out, for an image that's always drawn at its own size.

Only PNG images are cooked into textures. Games load them with `GpuDevice.LoadTexture` from [DNA Engine](https://github.com/bottlenoselabs/sdk/blob/main/src/cs/production/DnaEngine/DnaEngine/README.md), which decompresses them for a GPU that can't read them, such as many phones'.

## Platforms

Windows, macOS and Linux, x64 and Arm64. `dotnet tool install` downloads only your platform's package, which carries [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross) to compile shaders, [msdf-atlas-gen](https://github.com/Chlumsky/msdf-atlas-gen) to cook fonts, bc7enc, from [bc7enc_rdo](https://github.com/richgel999/bc7enc_rdo), to compress textures, and [meshoptimizer](https://github.com/zeux/meshoptimizer) to optimize and compress models' meshes.

Licenses: Assetyard is MIT, and so is [Roslyn](https://github.com/dotnet/roslyn), which reads shaders in C#. SDL_shadercross and SDL are zlib, SPIRV-Cross is Apache 2.0, and DirectXShaderCompiler is LLVM's University of Illinois/NCSA license. msdf-atlas-gen and msdfgen are MIT, and FreeType, in it, has its own license. bc7enc_rdo and meshoptimizer are MIT, and LodePNG and miniz, in bc7enc_rdo, are zlib and Apache 2.0. CLDR's plural rules are under the Unicode License. Their texts are in the tool's `Licenses/`, `shadercross/licenses/`, `msdf-atlas-gen/licenses/`, `bc7enc/licenses/` and `meshoptimizer/licenses/` folders. The shaders, models, fonts, textures and texts you cook are yours: none of these licenses apply to them, except the Unicode License to the plural rules in cooked texts, whose text `bottlenoselabs.Sdk.GameApp` puts in the published game.

Built by [bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk).
