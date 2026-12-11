# Licenses

Everything here is free to use, also in commercial and closed-source projects. Your games, apps, libraries and assets stay yours: no license here asks you to publish your source code, or to use a particular license for it.

This page says what each package contains, and what to include when you ship something made with it. It's a summary, not legal advice: the license texts are what counts.

## What's in each package

Every package on NuGet.org has the license texts of what's in it.

| Package | License | Contains |
| --- | --- | --- |
| `bottlenoselabs.Sdk.*` | MIT | Only this repository's work |
| `bottlenoselabs.Templates` | MIT-0 | Only this repository's work |
| `bottlenoselabs.DnaEngine` | MIT | This repository's work, [Dear ImGui](https://github.com/ocornut/imgui) with [dear_bindings](https://github.com/dearimgui/dear_bindings) (MIT), and the text of the Unicode License, for the plural rules in cooked texts |
| `bottlenoselabs.DnaEngine.Editor` | MIT | Only this repository's work |
| `bottlenoselabs.SDL` | MIT | Only this repository's work |
| `bottlenoselabs.SDL.Native` | zlib | [SDL](https://github.com/libsdl-org/SDL) |
| `bottlenoselabs.SDL.Ttf` | MIT, zlib and the FreeType License | This repository's work, and [SDL_ttf](https://github.com/libsdl-org/SDL_ttf) (zlib) with [FreeType](https://freetype.org) (the FreeType License), [HarfBuzz](https://github.com/harfbuzz/harfbuzz), [PlutoSVG](https://github.com/sammycage/plutosvg) and [PlutoVG](https://github.com/sammycage/plutovg) (MIT) |
| `bottlenoselabs.SDL.ShaderCross.Native` | zlib, Apache 2.0, NCSA and MIT | [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross) (zlib), [SPIRV-Cross](https://github.com/KhronosGroup/SPIRV-Cross) (Apache 2.0), and [DirectXShaderCompiler](https://github.com/microsoft/DirectXShaderCompiler) (NCSA) with the libraries in it (Apache 2.0 and MIT) |
| `bottlenoselabs.Assetyard` | MIT, zlib, Apache 2.0, NCSA, the FreeType License and the Unicode License | Assetyard (MIT), [Roslyn](https://github.com/dotnet/roslyn) (MIT), the same as `SDL.ShaderCross.Native` with SDL, [msdf-atlas-gen](https://github.com/Chlumsky/msdf-atlas-gen) with [msdfgen](https://github.com/Chlumsky/msdfgen) (MIT) and [FreeType](https://freetype.org) (the FreeType License), [bc7enc_rdo](https://github.com/richgel999/bc7enc_rdo) (MIT) with [LodePNG](https://github.com/lvandeve/lodepng) (zlib) and [miniz](https://github.com/richgel999/miniz) (Apache 2.0), [meshoptimizer](https://github.com/zeux/meshoptimizer) (MIT), and the plural rules of [CLDR](https://cldr.unicode.org) (the Unicode License) |
| `bottlenoselabs.Assetyard.Models3D.Blender` | MIT | Only this repository's work |
| `bottlenoselabs.Assetyard.Shaders` | MIT | Only this repository's work |

## Shipping a game

Most licenses ask you to include their text with every copy. With `bottlenoselabs.Sdk.GameApp`, `dotnet publish` does that: the published game has a `Licenses` folder next to its executable, with:

| In `Licenses/` | What it's for |
| --- | --- |
| `bottlenoselabs.DnaEngine/`, `bottlenoselabs.DnaEngine.Editor/`, `bottlenoselabs.SDL/` | This repository's code; Dear ImGui, which is only in the game if you set `IsEnabledImGui` to `true` for Release; and the Unicode License, for the plural rules that Assetyard cooks into the game's texts |
| `bottlenoselabs.SDL.Native/` | SDL |
| `bottlenoselabs.SDL.Ttf/` | SDL_ttf and what's in it |
| `dotnet/` | .NET, which NativeAOT compiles into the game |
| A folder for each other package | What you added with `PackageReference` |
| The files in your project's own `Licenses` folder | What you added otherwise |

Two things are up to you:

- **Fonts, sounds, models and other files you didn't make.** Put their license texts in a `Licenses` folder next to your project file.
- **Packages without a license text.** Not all have one. Publishing names those, so that you can add it to your project's `Licenses` folder. Also check that their licenses suit your game: publishing copies the texts, but doesn't read them.

On macOS, the folder is in `MyGame.app/Contents/Resources/`, and on Linux in `MyGame.AppDir/usr/bin/`. To show the licenses in the game instead, for example on a credits screen, set `IsEnabledPublishLicenses` to `false`.

An AppImage also starts with a small program from [AppImage](https://github.com/AppImage/type2-runtime), which has its own licenses.

## Using the tools

These ask nothing of what you make with them:

- **The templates** are under MIT-0, which is MIT without having to keep the notice. A project that you start from one is yours, under any license you like.
- **The SDKs** (`bottlenoselabs.Sdk.*`) are settings for the build. The packages that an SDK adds to your project do end up in it: those in the table above for games, [MudBlazor](https://github.com/MudBlazor/MudBlazor) (MIT) for web apps.
- **Assetyard** only makes files. The shaders, models and fonts it cooks are yours, as far as what you made them from is. A cooked font has the font file in it, so the font's own license still applies to your game. Cooked texts have plural rules from CLDR in them, under the Unicode License, whose text publishing includes.
- **Blender** is under the GPL, but isn't in any package: Assetyard starts the one that you installed. The GPL is about Blender itself, [not about what you make with it](https://www.blender.org/about/license/).
- **xUnit** (Apache 2.0) is only in your tests.

## Changing or copying this repository's code

You can, under the [MIT license](../LICENSE): keep its copyright line and text with your copy. The templates, in `src/cs/production/Sdks/Templates`, don't ask for that. Code from others is in `ext/`, each with its own license.
