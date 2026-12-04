# Licenses

Everything here is free to use, also in commercial and closed-source projects. Your games, apps, libraries and assets stay yours: no license here asks you to publish your source code, or to use a particular license for it.

This page says what each package contains, and what to include when you ship something made with it. It's a summary, not legal advice: the license texts are what counts.

## What's in each package

Every package on NuGet.org has the license texts of what's in it.

| Package | License | Contains |
| --- | --- | --- |
| `bottlenoselabs.Sdk.*`, `bottlenoselabs.Templates` | MIT | Only this repository's work |
| `bottlenoselabs.SDL` | MIT | Only this repository's work |
| `bottlenoselabs.GameEngine` | MIT | This repository's work, and [Dear ImGui](https://github.com/ocornut/imgui) with [dear_bindings](https://github.com/dearimgui/dear_bindings) (MIT) |
| `bottlenoselabs.SDL.Native` | zlib | [SDL](https://github.com/libsdl-org/SDL) |
| `bottlenoselabs.SDL.ShaderCross.Native` | zlib, Apache 2.0, NCSA and MIT | [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross) (zlib), [SPIRV-Cross](https://github.com/KhronosGroup/SPIRV-Cross) (Apache 2.0), and [DirectXShaderCompiler](https://github.com/microsoft/DirectXShaderCompiler) (NCSA) with the libraries in it (Apache 2.0 and MIT) |
| `bottlenoselabs.Assetyard` | MIT, zlib, Apache 2.0 and NCSA | Assetyard (MIT), and the same as `SDL.ShaderCross.Native` with SDL |
| `bottlenoselabs.Assetyard.Models3D.Blender` | MIT | Only this repository's work |

## Shipping a game

Include the license texts of what's in your game, for example in a `Licenses` folder next to it, or on a credits screen. Publishing doesn't do this for you.

| In your game | License | Text |
| --- | --- | --- |
| `bottlenoselabs.SDL` and `bottlenoselabs.GameEngine` | MIT | `LICENSE` in either package |
| .NET, which NativeAOT compiles into your game | MIT | `LICENSE.txt` and `ThirdPartyNotices.txt` in the folder .NET is installed in |
| SDL | zlib | `SDL-LICENSE.txt` in `bottlenoselabs.SDL.Native`. Only required with its source code, but good to include |
| Dear ImGui, only if you set `IsEnabledImGui` to `true` for Release | MIT | `ImGui-LICENSE.txt` in `bottlenoselabs.GameEngine` |
| SDL_shadercross, only if you added `bottlenoselabs.SDL.ShaderCross.Native` | See above | The `licenses` folder in that package |
| Other packages, fonts, sounds and models that you added | Theirs | Theirs |

NuGet keeps packages in `~/.nuget/packages/<package>/<version>/`, with the name in lowercase.

An AppImage also starts with a small program from [AppImage](https://github.com/AppImage/type2-runtime), which has its own licenses.

## Using the tools

Nothing of these ends up in what you ship, so they ask nothing of it:

- **The SDKs** (`bottlenoselabs.Sdk.*`) are settings for the build. The packages that an SDK adds to your project do end up in it: those in the table above for games, [MudBlazor](https://github.com/MudBlazor/MudBlazor) (MIT) for web apps.
- **Assetyard** only makes files. The shaders and models it cooks are yours, as far as what you made them from is.
- **Blender** is under the GPL, but isn't in any package: Assetyard starts the one that you installed. The GPL is about Blender itself, [not about what you make with it](https://www.blender.org/about/license/).
- **xUnit** (Apache 2.0) is only in your tests.

## Changing or copying this repository's code

You can, under the [MIT license](../LICENSE): keep its copyright line and text with your copy. Code from others is in `ext/`, each with its own license.
