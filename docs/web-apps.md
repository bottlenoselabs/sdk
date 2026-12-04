# Web apps

A web app is two projects, each on its own SDK:

| Project | SDK | Wraps | Runs |
| --- | --- | --- | --- |
| The front end | `bottlenoselabs.Sdk.WebApp` | `Microsoft.NET.Sdk.BlazorWebAssembly` | In the browser, as WebAssembly |
| The back end | `bottlenoselabs.Sdk.WebApi` | `Microsoft.NET.Sdk.Web` | On a server, as a native executable |

Types both use, such as requests and responses, go in a third project on `bottlenoselabs.Sdk.Library`, which both reference. The `bl-webapp` template creates all three: `MyWebApp.Web`, `MyWebApp.Api` and `MyWebApp.Shared`.

Both SDKs add the [settings every Bottlenose Labs SDK has](reference.md).

## The front end: bottlenoselabs.Sdk.WebApp

```xml
<Project Sdk="bottlenoselabs.Sdk.WebApp">

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
  </PropertyGroup>

</Project>
```

A [Blazor WebAssembly](https://learn.microsoft.com/aspnet/core/blazor/) app: Razor components in C#, run by .NET in the browser. The SDK adds:

- **Blazor WebAssembly**: `Microsoft.AspNetCore.Components.WebAssembly`, with the version of the .NET runtime you build for, and its development server for `dotnet run`.
- **[MudBlazor](https://mudblazor.com)** for components and theming. Set `MudBlazorPackageVersion` to use another version.
- **Placeholders in `wwwroot/index.html`**: `#[.{fingerprint}]` in file names and `<script type="importmap"></script>` are filled in when you build, so browsers cache each file until it changes.

To use MudBlazor, call `builder.Services.AddMudServices()` in `Program.cs`, add `<MudThemeProvider />`, `<MudPopoverProvider />`, `<MudDialogProvider />` and `<MudSnackbarProvider />` to `App.razor`, and link `_content/MudBlazor/MudBlazor.min.css` and `_content/MudBlazor/MudBlazor.min.js` in `index.html`. The template does all of this.

### Publishing the front end

```bash
dotnet publish ./src/cs/MyWebApp.Web
```

The output in `wwwroot/` is static files: serve them from any web server or CDN, such as nginx. NativeAOT doesn't apply to WebAssembly. Instead, Release is trimmed: unused code is removed, so the browser downloads less. Files are also compressed with Brotli and gzip.

## The back end: bottlenoselabs.Sdk.WebApi

```xml
<Project Sdk="bottlenoselabs.Sdk.WebApi">

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
  </PropertyGroup>

</Project>
```

An ASP.NET Core app, so everything you know about ASP.NET Core still applies.

### NativeAOT

Release publishes compile the back end to native code with NativeAOT. It starts in milliseconds and uses less memory than a JIT-compiled app, which matters most when you pay for memory or scale to zero.

NativeAOT has one big rule: no code generation at runtime and no reflection over types the compiler can't see. In practice:

| Works | Doesn't work |
| --- | --- |
| Minimal APIs (`app.MapGet`, `app.MapPost`, ...) | MVC controllers |
| `WebApplication.CreateSlimBuilder` | Razor Pages and Blazor Server |
| `System.Text.Json` with a `JsonSerializerContext` | Reflection-based JSON serialization |
| Configuration binding (`builder.Configuration.Get<T>()`) | Most of Entity Framework Core |
| Dapper with its AOT support, or raw ADO.NET | Libraries that build code at runtime |

You don't have to remember this list: the NativeAOT analyzers are on in Debug too, so code that won't work with NativeAOT has a warning as you write it, and [fails the build in CI](reference.md#warnings-and-errors).

ASP.NET Core only turns on its source generators for minimal APIs and configuration binding when you publish with NativeAOT. The SDK turns them on in every configuration (`EnableRequestDelegateGenerator`, `EnableConfigurationBindingGenerator`), so minimal APIs pass the analyzers in Debug too.

### Publishing the back end

```bash
dotnet publish ./src/cs/MyWebApp.Api --runtime linux-x64
```

Publish on the operating system you deploy to: NativeAOT can't build a Linux executable on Windows or macOS. For a container, publish inside a Linux build image, or in CI on a Linux runner.

The publish folder has only what the server runs: debug symbols (`.pdb`, `.dSYM`, `.dbg`) and documentation files (`.xml`) are left out, and the executable is stripped. The symbols stay in `artifacts/bin/` for reading crash reports. To publish them anyway, set `IsEnabledPublishDebugSymbols` to `true`.

## JSON shared by both

Every type that goes between the front end and the back end as JSON needs a line in a `JsonSerializerContext`, so the serializer is generated at build time instead of using reflection: the back end has no reflection with NativeAOT, and the front end is trimmed. Put it in the shared project:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyWebApp.Shared;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Greeting))]
public sealed partial class SharedJsonContext : JsonSerializerContext;
```

The back end registers it once in `Program.cs`:

```csharp
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, SharedJsonContext.Default));
```

The front end passes it when it calls the back end:

```csharp
var greeting = await Http.GetFromJsonAsync(new Uri("api/greeting", UriKind.Relative), SharedJsonContext.Default.Greeting);
```

## Calling the back end from the front end

In development, the front end and the back end run at different addresses (the template uses `http://localhost:5000` and `http://localhost:5080`). The front end reads the back end's address from `wwwroot/appsettings.json`, and the back end allows calls from the front end's address with CORS. In production, set both to your real addresses, or serve both from one address through a reverse proxy.
