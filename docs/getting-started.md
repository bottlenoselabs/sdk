# Getting started

This guide gets you from nothing to a running project on one of these SDKs. It assumes you know C# and the `dotnet` command line, but not MSBuild SDKs.

> [!NOTE]
> Replace `<version>` below with a version from [Releases](https://github.com/bottlenoselabs/sdk/releases). Versions are the year, the month, and a number: `26.12.0` is the first release of December 2026. To try a pre-release, name its version, for example `bottlenoselabs.Templates@26.12.0-rc.1`.

## What you need

- The [.NET 11 SDK](https://dotnet.microsoft.com/download).
- Git.
- To publish native executables (`dotnet publish` in Release), the C/C++ linker of your operating system:
  - Windows: Visual Studio or the Build Tools, with the "Desktop development with C++" workload.
  - macOS: Xcode (`xcode-select --install` is enough to build; the full Xcode is not required).
  - Linux: `clang` and `zlib` development files, for example `sudo apt install clang zlib1g-dev`.

You can build and run in Debug without the linker; it is only needed for NativeAOT.

## Start a new repository from a template

The quickest start. Each template creates a whole repository: the project, `global.json`, `.gitignore`, `.editorconfig`, a README, and GitHub Actions workflows. The one for games also has a `.gitattributes`, which says which assets are binary files.

```bash
dotnet new install bottlenoselabs.Templates
dotnet new bl-game --name MyGame
cd MyGame
git init
dotnet run --project ./src/cs/MyGame
```

| Template | Creates |
| --- | --- |
| `bl-game` | A game on `bottlenoselabs.Sdk.GameApp`. CI builds it, then publishes it for Windows, macOS and Linux |
| `bl-webapp` | A web app: a Blazor WebAssembly front end with MudBlazor on `bottlenoselabs.Sdk.WebApp`, and an ASP.NET Core back end on `bottlenoselabs.Sdk.WebApi`, ready for NativeAOT |
| `bl-lib` | A library on `bottlenoselabs.Sdk.Library`, with a workflow that releases it to NuGet.org |

Run `git init` before the first build. The SDK puts all build output in an `artifacts/` folder at the Git repository root; outside a Git repository it falls back to a folder next to each project.

The new repository pins the SDK and the reusable workflows to the same release the templates came from. To upgrade later, change the versions in `global.json` and the `@v<version>` tags in `.github/workflows/`.

## Use an SDK in an existing project

1. Pin the SDK version in a `global.json` file at the root of your repository. List only the SDKs you use:

   ```json
   {
     "sdk": {
       "version": "11.0.100",
       "rollForward": "latestFeature"
     },
     "msbuild-sdks": {
       "bottlenoselabs.Sdk.Library": "<version>",
       "bottlenoselabs.Sdk.Tool": "<version>",
       "bottlenoselabs.Sdk.Tests": "<version>",
       "bottlenoselabs.Sdk.WebApi": "<version>",
       "bottlenoselabs.Sdk.WebApp": "<version>",
       "bottlenoselabs.Sdk.GameApp": "<version>"
     }
   }
   ```

2. Change the `Sdk` attribute in your `.csproj`:

   | If the project is | Replace | With |
   | --- | --- | --- |
   | A library | `Microsoft.NET.Sdk` | `bottlenoselabs.Sdk.Library` |
   | A command line tool, or another console app | `Microsoft.NET.Sdk` | `bottlenoselabs.Sdk.Tool` |
   | Tests | `Microsoft.NET.Sdk` | `bottlenoselabs.Sdk.Tests`, which also needs [a line in `global.json`](reference.md#bottlenoselabssdktests) |
   | An ASP.NET Core back end | `Microsoft.NET.Sdk.Web` | `bottlenoselabs.Sdk.WebApi` |
   | A Blazor WebAssembly front end | `Microsoft.NET.Sdk.BlazorWebAssembly` | `bottlenoselabs.Sdk.WebApp` |
   | A game | `Microsoft.NET.Sdk` | `bottlenoselabs.Sdk.GameApp` |

   ```xml
   <Project Sdk="bottlenoselabs.Sdk.Tool">

     <PropertyGroup>
       <TargetFramework>net11.0</TargetFramework>
     </PropertyGroup>

   </Project>
   ```

3. Remove settings the SDK now provides, such as `Nullable`, `ImplicitUsings`, `LangVersion` and `AllowUnsafeBlocks`. See the [reference](reference.md) for the full list.

4. Build. The SDK turns on all .NET analyzers, so an existing project usually has many warnings on the first build. [In CI they're errors](reference.md#warnings-and-errors). To turn a rule down while you work through it, add it to `.editorconfig`:

   ```ini
   [*.cs]
   dotnet_diagnostic.CA1515.severity = suggestion
   ```

## Debug and Release

The SDKs use the two build configurations for two different jobs:

| | Debug | Release |
| --- | --- | --- |
| For | Prototyping and day-to-day work | Shipping |
| Compiles to | .NET IL, run by the JIT | Native code, with NativeAOT (`dotnet publish` only) |
| Build speed | Fast | Slower |
| Startup | JIT warm-up | Instant, no JIT |

```bash
dotnet run --project ./src/cs/MyGame                         # Debug
dotnet publish ./src/cs/MyGame --runtime osx-arm64           # Release, native
```

`dotnet publish` uses Release by default. `dotnet build -c Release` and `dotnet run -c Release` still use the JIT; only `dotnet publish` compiles to native code.

NativeAOT can't run code that depends on runtime code generation or unbounded reflection. The SDK turns on the NativeAOT and trimming analyzers in Debug too, so you find those problems while you write the code rather than when you first publish.

## Next

- [Games](games.md): assets, icons, packaging for each platform.
- [Game tools](game-tools.md) and [testing games](testing-games.md).
- [Web apps](web-apps.md): writing ASP.NET Core code that works with NativeAOT.
- [Workflows](workflows.md): the reusable GitHub Actions workflows.
- [Reference](reference.md): every property the SDKs set.
