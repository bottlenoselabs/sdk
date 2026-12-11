# bottlenoselabs/sdk

Software development kits (SDKs) for C# projects at [Bottlenose Labs](https://github.com/bottlenoselabs).

## Why?

Configures your `.csproj` with settings and libraries. Any setting can still be overridden.

- **Debug for prototyping, Release for shipping.** Release compiles to native code with NativeAOT.
- **Strict code analysis.** Every .NET analyzer rule, and nullable reference types. Problems are warnings while you write code, and errors in CI.
- **Games that ship.** DNA Engine on top of SDL, an assets folder, icons, and a Windows `.exe`, macOS `.app` or Linux AppImage.
- **Web apps.** A WebAssembly front end with MudBlazor, and a NativeAOT back end with problems shown in Debug, not at publish time.

## SDKs

Use one in your `.csproj`:

```xml
<Project Sdk="bottlenoselabs.Sdk.GameApp" />
```

| SDK | For | Wraps |
| --- | --- | --- |
| `bottlenoselabs.Sdk.Library` | Libraries | `Microsoft.NET.Sdk` |
| `bottlenoselabs.Sdk.Tool` | Command line tools | `Microsoft.NET.Sdk` |
| `bottlenoselabs.Sdk.Tests` | Tests using xUnit | `Microsoft.NET.Sdk` |
| `bottlenoselabs.Sdk.WebApp` | Web apps using WebAssembly | `Microsoft.NET.Sdk.BlazorWebAssembly` |
| `bottlenoselabs.Sdk.WebApi` | Web APIs using ASP.NET Core | `Microsoft.NET.Sdk.Web` |
| `bottlenoselabs.Sdk.GameApp` | Games using DNA Engine | `Microsoft.NET.Sdk` |

| Library | What it is | Added by |
| --- | --- | --- |
| `bottlenoselabs.DnaEngine` | DNA Engine, what games are made of, on top of SDL: [windows, input, audio and the GPU](src/cs/production/DnaEngine/DnaEngine/README.md), [text](src/cs/production/DnaEngine/DnaEngine.Text/README.md) [in the player's language](src/cs/production/DnaEngine/DnaEngine.Text/README.md#texts-in-the-players-language), [user interfaces](src/cs/production/DnaEngine/DnaEngine.UI/README.md), [3D models](src/cs/production/DnaEngine/DnaEngine.Models3D.Gltf/README.md), [commands and a developer menu](docs/games.md#commands-and-the-developer-menu), [tools over the game](docs/game-tools.md) with [Dear ImGui](https://github.com/ocornut/imgui), and [tests that play it](docs/testing-games.md) | `bottlenoselabs.Sdk.GameApp` |
| `bottlenoselabs.DnaEngine.Editor` | [An editor](docs/game-tools.md#the-editor) shown over the game while it runs, for its assets and models | `bottlenoselabs.Sdk.GameApp` |
| `bottlenoselabs.SDL` | [SDL 3](https://github.com/libsdl-org/SDL)'s 1:1 bindings for C# | `bottlenoselabs.DnaEngine` |
| `bottlenoselabs.SDL.Native` | SDL's native library for Windows, macOS and Linux | `bottlenoselabs.SDL` |
| `bottlenoselabs.SDL.Ttf` | [SDL_ttf 3](https://github.com/libsdl-org/SDL_ttf)'s 1:1 bindings for C#, and its native library | `bottlenoselabs.DnaEngine` |
| `bottlenoselabs.SDL.ShaderCross.Native` | [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross)'s native library, for apps that compile shaders while they run | You, when you need it |
| `bottlenoselabs.Assetyard.Models3D.Blender` | Describe 3D models in C#, which Assetyard cooks with Blender | Your model scripts, with `#:package` |
| `bottlenoselabs.Assetyard.Shaders` | Write shaders in C#, which Assetyard cooks. An experiment, for simple shaders | Your shaders, with `#:package` |

| Tool | What it is | Install |
| --- | --- | --- |
| `bottlenoselabs.Assetyard` | Cooks a game's assets, such as shaders, 3D models, fonts and texts in each language, from `Assets/Raw` into `Assets/Cooked`: once, or while the game runs | `dotnet tool install bottlenoselabs.Assetyard` |

## Quick start

```bash
dotnet new install bottlenoselabs.Templates
dotnet new bl-game --name MyGame        # or bl-webapp, bl-lib
cd MyGame
git init
dotnet run --project ./src/cs/MyGame
```

## Documentation

1. [Getting started](docs/getting-started.md): templates, and adding an SDK to an existing project.
2. [Games](docs/games.md): DNA Engine, assets, icons, commands and the developer menu, and publishing for Windows, macOS and Linux.
3. [Game tools](docs/game-tools.md): an editor and your own tools, shown over the game while it runs.
4. [Testing games](docs/testing-games.md): tests that play the game, without showing a window.
5. [Web apps](docs/web-apps.md): ASP.NET Core code that works with NativeAOT.
6. [Workflows](docs/workflows.md): the reusable GitHub Actions workflows and releasing to NuGet.org.
7. [Reference](docs/reference.md): every property the SDKs set, and how to change it.
8. [Licenses](docs/licenses.md): what each package contains, and what to include when you ship a game.
9. [Contributing](CONTRIBUTING.md): how the SDKs work, testing, and releasing.

## License

[MIT](LICENSE). What you make with the templates is yours, without having to keep a notice. Packages that also contain code from others, such as SDL, have its [licenses](docs/licenses.md) too.
