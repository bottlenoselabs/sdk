# MyWebApp

A C# web app: a [Blazor WebAssembly](https://learn.microsoft.com/aspnet/core/blazor/) front end with [MudBlazor](https://mudblazor.com), and an ASP.NET Core back end. Built on [`bottlenoselabs.Sdk.WebApp` and `bottlenoselabs.Sdk.WebApi`](https://github.com/bottlenoselabs/sdk).

| Project | What it is |
| --- | --- |
| `MyWebApp.Web` | The front end. Runs in the browser as WebAssembly |
| `MyWebApp.Api` | The back end. An ASP.NET Core minimal API |
| `MyWebApp.Contracts` | Types both share, and their JSON |

## Develop

Run the API and the web app, each in its own terminal:

```bash
dotnet run --project ./src/cs/MyWebApp.Api    # http://localhost:5080
dotnet run --project ./src/cs/MyWebApp.Web    # http://localhost:5000
```

Open http://localhost:5000 and press the button to call the API. The web app finds the API through `ApiBaseAddress` in `MyWebApp.Web/wwwroot/appsettings.json`, and the API lets the web app call it through `WebAppOrigin` in `MyWebApp.Api/appsettings.json`.

## Publish

```bash
dotnet publish ./src/cs/MyWebApp.Web                         # static files in wwwroot/, for any web server
dotnet publish ./src/cs/MyWebApp.Api --runtime linux-x64     # one native executable
```

The web app is trimmed, so it downloads only the code it uses. The API is compiled to native code with NativeAOT. Both need source-generated JSON: add each type they exchange to `ContractsJsonContext`. In the API, use minimal APIs: MVC, Razor Pages and most of Entity Framework Core are not NativeAOT-compatible.
