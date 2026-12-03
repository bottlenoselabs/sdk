# bottlenoselabs/sdk

Software development kits (SDKs) for C# projects at [Bottlenose Labs](https://github.com/bottlenoselabs).

## Why?

Configures your `.csproj` with settings and libraries. Any setting can still be overridden.

- **Debug for prototyping, Release for shipping.** Release compiles to native code with NativeAOT.
- **Strict code analysis.** Every .NET analyzer rule, nullable reference types, and warnings as errors.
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
| `bottlenoselabs.SDL` | [SDL 3](https://github.com/libsdl-org/SDL) for C#: an idiomatic API and 1:1 bindings | `bottlenoselabs.Sdk.GameApp` |
| `bottlenoselabs.SDL.Native` | SDL's native library for Windows, macOS and Linux | `bottlenoselabs.SDL` |
| `bottlenoselabs.SDL.ShaderCross.Native` | [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross)'s native library, for apps that compile shaders while they run | You, when you need it |
| `bottlenoselabs.SDL.Models3D.Gltf` | Load 3D models from `.glb` files (binary glTF) and draw them with SDL's GPU API | You, when you need it |
| `bottlenoselabs.Assetyard.Models3D.Blender` | Describe 3D models in C#, which Assetyard cooks with Blender | Your model scripts, with `#:package` |

| Tool | What it is | Install |
| --- | --- | --- |
| `bottlenoselabs.Assetyard` | Cooks a game's assets, such as shaders and 3D models, from `Assets/Raw` into `Assets/Cooked`: once, or while the game runs | `dotnet tool install bottlenoselabs.Assetyard` |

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
3. [Web apps](docs/web-apps.md): ASP.NET Core code that works with NativeAOT.
4. [Workflows](docs/workflows.md): the reusable GitHub Actions workflows and releasing to NuGet.org.
5. [Reference](docs/reference.md): every property the SDKs set, and how to change it.
6. [Contributing](CONTRIBUTING.md): how the SDKs work, testing, and releasing.
