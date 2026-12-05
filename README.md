# bottlenoselabs/sdk

Software development kits (SDKs) for C# projects at [Bottlenose Labs](https://github.com/bottlenoselabs).

## Why?

Configures your `.csproj` with settings and libraries. Any setting can still be overridden.

- **Debug for prototyping, Release for shipping.** Release compiles to native code with NativeAOT.
- **Strict code analysis.** Every .NET analyzer rule, and nullable reference types. Problems are warnings while you write code, and errors in CI.
- **Games that ship.** SDL, an assets folder, icons, and a Windows `.exe`, macOS `.app` or Linux AppImage.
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
| `bottlenoselabs.Sdk.GameApp` | Games using SDL | `Microsoft.NET.Sdk` |

| Library | What it is | Added by |
| --- | --- | --- |
| `bottlenoselabs.GameEngine` | What games are made of, on top of SDL: [3D models](src/cs/production/GameEngine/SDL.Models3D.Gltf/README.md), [tools over the game](docs/game-tools.md) with [Dear ImGui](https://github.com/ocornut/imgui), and [tests that play it](docs/testing-games.md) | `bottlenoselabs.Sdk.GameApp` |
| `bottlenoselabs.SDL` | [SDL 3](https://github.com/libsdl-org/SDL) for C#: an idiomatic API and 1:1 bindings | `bottlenoselabs.GameEngine` |
| `bottlenoselabs.SDL.Native` | SDL's native library for Windows, macOS and Linux | `bottlenoselabs.SDL` |
| `bottlenoselabs.SDL.Ttf` | Text drawn with the GPU, sharp at any size, from fonts that Assetyard cooks; and [SDL_ttf](https://github.com/libsdl-org/SDL_ttf), which lays it out, for C#: 1:1 bindings and its native library | You, when you need it |
| `bottlenoselabs.SDL.UI` | Menus, HUDs and inventories for games, on the screen or in a 3D world: the [four types of game UI](src/cs/production/GameEngine/SDL.UI/README.md), with layout, and buttons for the mouse, keyboard and gamepads | You, when you need it |
| `bottlenoselabs.SDL.ShaderCross.Native` | [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross)'s native library, for apps that compile shaders while they run | You, when you need it |
| `bottlenoselabs.Assetyard.Models3D.Blender` | Describe 3D models in C#, which Assetyard cooks with Blender | Your model scripts, with `#:package` |
| `bottlenoselabs.Assetyard.Shaders` | Write shaders in C#, which Assetyard cooks. An experiment, for simple shaders | Your shaders, with `#:package` |

| Tool | What it is | Install |
| --- | --- | --- |
| `bottlenoselabs.Assetyard` | Cooks a game's assets, such as shaders, 3D models and fonts, from `Assets/Raw` into `Assets/Cooked`: once, or while the game runs | `dotnet tool install bottlenoselabs.Assetyard` |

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
2. [Games](docs/games.md): SDL, assets, icons, and publishing for Windows, macOS and Linux.
3. [Game tools](docs/game-tools.md): an editor and your own tools, shown over the game while it runs.
4. [Testing games](docs/testing-games.md): tests that play the game, without showing a window.
5. [Web apps](docs/web-apps.md): ASP.NET Core code that works with NativeAOT.
6. [Workflows](docs/workflows.md): the reusable GitHub Actions workflows and releasing to NuGet.org.
7. [Reference](docs/reference.md): every property the SDKs set, and how to change it.
8. [Licenses](docs/licenses.md): what each package contains, and what to include when you ship a game.
9. [Contributing](CONTRIBUTING.md): how the SDKs work, testing, and releasing.

## License

[MIT](LICENSE). What you make with the templates is yours, without having to keep a notice. Packages that also contain code from others, such as SDL, have its [licenses](docs/licenses.md) too.
