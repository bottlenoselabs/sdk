# bottlenoselabs/sdk

MSBuild SDKs, project templates, and reusable GitHub Actions workflows for C#: modern defaults, strict code analysis, and native compilation with NativeAOT for Release builds.

| Package | For | Wraps |
| --- | --- | --- |
| `bottlenoselabs.Sdk.Library` | Libraries | `Microsoft.NET.Sdk` |
| `bottlenoselabs.Sdk.Tool` | Command line tools and other console apps | `Microsoft.NET.Sdk` |
| `bottlenoselabs.Sdk.Tests` | Test projects, with xUnit | `Microsoft.NET.Sdk` |
| `bottlenoselabs.Sdk.WebApi` | ASP.NET Core back ends and APIs | `Microsoft.NET.Sdk.Web` |
| `bottlenoselabs.Sdk.WebApp` | Blazor WebAssembly front ends, with MudBlazor | `Microsoft.NET.Sdk.BlazorWebAssembly` |
| `bottlenoselabs.Sdk.GameApp` | Games with SDL: assets, icons, and `.exe`, `.app` and AppImage output | `Microsoft.NET.Sdk` |
| `bottlenoselabs.Templates` | `dotnet new` templates: `bl-game`, `bl-webapp`, `bl-lib` | |

## Use

Pin the SDK in `global.json`:

```json
{
  "msbuild-sdks": {
    "bottlenoselabs.Sdk.GameApp": "<version>"
  }
}
```

Then use it in your project file:

```xml
<Project Sdk="bottlenoselabs.Sdk.GameApp" />
```

Or start a new repository from a template:

```bash
dotnet new install bottlenoselabs.Templates
dotnet new bl-game --name MyGame
```

## Documentation

- [Getting started](https://github.com/bottlenoselabs/sdk/blob/main/docs/getting-started.md)
- [Games](https://github.com/bottlenoselabs/sdk/blob/main/docs/games.md)
- [Game tools](https://github.com/bottlenoselabs/sdk/blob/main/docs/game-tools.md)
- [Testing games](https://github.com/bottlenoselabs/sdk/blob/main/docs/testing-games.md)
- [Web apps](https://github.com/bottlenoselabs/sdk/blob/main/docs/web-apps.md)
- [Workflows](https://github.com/bottlenoselabs/sdk/blob/main/docs/workflows.md)
- [Reference](https://github.com/bottlenoselabs/sdk/blob/main/docs/reference.md)
- [Licenses](https://github.com/bottlenoselabs/sdk/blob/main/docs/licenses.md)

Source, issues and releases: [github.com/bottlenoselabs/sdk](https://github.com/bottlenoselabs/sdk). MIT license.
