# Reference

Every property the SDKs set, and how to change it.

## How to change a setting

Every value below is a default. Set the property in your `.csproj`, or in a `Directory.Build.props` file to change it for every project under a folder:

```xml
<PropertyGroup>
  <IsEnabledAnalyzers>false</IsEnabledAnalyzers>
</PropertyGroup>
```

Most settings are applied before your project file is read, so your value wins. The few that depend on your project's `OutputType` or `Configuration` are applied right after your project file is read, and only when you haven't set them yourself.

To change how strict a single analyzer or code style rule is, use `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.IDE0055.severity = warning
```

## Every SDK

These apply to every `bottlenoselabs.Sdk.*` package. The sections after this one have what each of them adds.

### Output

| Property | Default |
| --- | --- |
| `GitRepositoryPath` | The closest folder above the project with a `.git` folder or file. Worktrees and submodules count |
| `UseArtifactsOutput` | `true` |
| `ArtifactsPath` | `<Git repository root>/artifacts`, or `artifacts` next to the project outside a Git repository |

All build output goes to one `artifacts/` folder, in `bin/`, `obj/` and `publish/` subfolders, instead of `bin/` and `obj/` in every project.

### Project

| Property | Default |
| --- | --- |
| `Version` | `0.0.0.0-pre` when not set |
| `NeutralLanguage` | `en` |

The SDKs don't set who a project belongs to: `Company`, `Authors`, `Copyright`, the package ID prefix and the package icon are yours to set. Put them in a `Directory.Build.props` at the root of your repository:

```xml
<Project>
  <PropertyGroup>
    <Company>Acme</Company>
    <Authors>Acme</Authors>
    <Copyright>© Acme Inc.</Copyright>
    <PackageIdPrefix>acme.</PackageIdPrefix>
  </PropertyGroup>
</Project>
```

### C#

| Property | Default |
| --- | --- |
| `LangVersion` | `latest` |
| `Nullable` | `enable` |
| `ImplicitUsings` | `enable` |
| `AllowUnsafeBlocks` | `true` |
| `GenerateDocumentationFile` | `true`, because the check for unnecessary usings (`IDE0005`) needs it |
| `NoWarn` | Adds `CS1591`, so public types and members don't need XML documentation |
| `MSBuildTreatWarningsAsErrors` | `true` [in CI](#warnings-and-errors), otherwise `false` |

### Compilation

| Property | Default |
| --- | --- |
| `PublishAot` | `true` for executables in Release: `dotnet publish` compiles to native code |
| `OptimizationPreference` | `Speed` for executables in Release |
| `EnableAotAnalyzer`, `EnableTrimAnalyzer`, `EnableSingleFileAnalyzer` | `true` for executables in every configuration |
| `IsAotCompatible` | `true` for libraries that target .NET 8 or later |

They don't apply to `bottlenoselabs.Sdk.Tests`. See [Debug and Release](getting-started.md#debug-and-release).

### Platform

Properties that describe the computer doing the build, for use in your own conditions:

| Property | Value |
| --- | --- |
| `IsWindows`, `IsMacOS`, `IsLinux`, `IsFreeBSD` | `true` for the current operating system |
| `Architecture` | The CPU architecture in lowercase: `x64`, `arm64`, ... |
| `Is32Bit`, `Is64Bit` | From `Architecture` |
| `DefineConstants` | Adds `WINDOWS`, `MACOS`, `LINUX` or `FREEBSD`, for `#if` in C# |

```xml
<ItemGroup Condition=" '$(IsWindows)' == 'true' ">
  <None Include="native/windows/*.dll" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

### Code analysis

| Property | Default |
| --- | --- |
| `IsEnabledAnalyzers` | `true`. Set to `false` to turn off everything in this table |
| `EnableNETAnalyzers`, `EnforceCodeStyleInBuild` | `true` |
| `AnalysisMode`, `AnalysisLevel` | `all`, `latest`: every .NET analyzer rule |
| `TreatWarningsAsErrors` | `true` [in CI](#warnings-and-errors), otherwise `false` |

The code style rules are in [`CodeAnalysis.globalconfig`](../src/cs/production/Sdks/Content/CodeAnalysis/CodeAnalysis.globalconfig). They follow StyleCop's conventions using the analyzers built into .NET, so StyleCop isn't needed. One rule is our own, for [parameters](#parameters-on-their-own-lines).

To require a header, such as a copyright notice, at the top of every C# file, set `file_header_template` in your `.editorconfig`. Files without it then have a warning:

```ini
[*.cs]
file_header_template = Copyright (c) Acme Inc. All rights reserved.
```

#### Warnings and errors

On your own computer, a project with warnings still builds and runs, so you can try code before it's finished. In CI, warnings are errors. The SDK knows it's in CI from the environment variable `CI`, which GitHub Actions and most other CI systems set, or from Azure Pipelines' `TF_BUILD`.

To check your code as CI does before you push it:

```bash
CI=true dotnet build
```

In PowerShell, that's `$env:CI = 'true'; dotnet build; $env:CI = $null`.

.NET only shows warnings when it compiles a project, so a second build without changes shows none. `CI=true dotnet build` does compile again after a local build.

To have errors everywhere, set `TreatWarningsAsErrors` to `true` in your project or `Directory.Build.props`.

#### Parameters on their own lines

`BLSTYLE0001` is a rule of the SDKs themselves, because .NET's analyzers don't have it. When a method, constructor, type, delegate, local function or indexer has 3 or more parameters, each has to be on its own line:

```csharp
public static Mesh CreateGrid(
    Vector2 size,
    int columns,
    int rows)
```

Lambdas and calls aren't checked. To fix a whole solution at once:

```bash
dotnet format analyzers <solution> --diagnostics BLSTYLE0001 --severity warn
```

To allow more or fewer parameters on one line, or turn the rule off, use your `.editorconfig`. The first two settings are also those of [Rider and ReSharper](https://www.jetbrains.com/help/rider/EditorConfig_CSHARP_LineBreaksPageSchema.html):

```ini
[*.cs]
csharp_max_formal_parameters_on_line = 3
csharp_max_primary_constructor_parameters_on_line = 3
# Or turn it off
dotnet_diagnostic.BLSTYLE0001.severity = none
```

#### Shaders in C#

[Shaders](../src/cs/production/Assetyard/Assetyard.Shaders/README.md#errors-and-warnings) aren't part of a project, so they don't use an SDK. The `bottlenoselabs.Assetyard.Shaders` package has the `BLSTYLE` rules for them, and `assetyard cook` prints the same warnings.

#### Rider and ReSharper

They have their own formatter, which doesn't agree with these rules by default. The templates' [`.editorconfig`](../src/cs/production/Sdks/Templates/shared/.editorconfig) has settings that make it agree. Copy them to use them in an existing repository.

### Code coverage

| Property | Default |
| --- | --- |
| `IsEnabledCodeCoverage` | Not set. Set to `false` to exclude the whole assembly from coverage reports with `[ExcludeFromCodeCoverage]` |

### NuGet

| Property | Default |
| --- | --- |
| `IsPackable` | `false`. Set to `true` in projects you publish as packages |
| `PackageOutputPath` | `<Git repository root>/nupkg`, or `nupkg` next to the project outside a Git repository |
| `PackageIdPrefix` | Not set. Set it, for example to `acme.`, to make every package ID that isn't set explicitly `acme.<AssemblyName>` |
| `RepositoryType` | `git` |

## bottlenoselabs.Sdk.Library

Wraps `Microsoft.NET.Sdk`, for libraries, including those that tools, games and web apps share. It has only the settings above.

## bottlenoselabs.Sdk.Tool

Wraps `Microsoft.NET.Sdk`, for command line tools and other console apps.

| Property | Default |
| --- | --- |
| `OutputType` | `Exe` |
| `IsEnabledPublishDebugSymbols` | Not set: debug symbols are left out of the published tool. Set to `true` to publish them |
| `PublishDocumentationFile`, `PublishReferencesDocumentationFiles` | `false` |

## bottlenoselabs.Sdk.Tests

Wraps `Microsoft.NET.Sdk`, for test projects with [xUnit](https://xunit.net). Files can use it without `using Xunit;`.

| Property | Default |
| --- | --- |
| `OutputType` | `Exe`, as xUnit v3 needs |
| `XunitPackageVersion` | The version of the `xunit.v3` package every test project references |
| `NoWarn` | Adds `CA2007`, so tests don't need `ConfigureAwait` |
| `PublishAot` | Not set: tests run with the JIT, in Release too |

xUnit runs on Microsoft.Testing.Platform. Choose it in `global.json`, so `dotnet test` uses it too:

```json
{
  "test": {
    "runner": "Microsoft.Testing.Platform"
  }
}
```

## bottlenoselabs.Sdk.WebApi

Wraps `Microsoft.NET.Sdk.Web`. See [Web apps](web-apps.md#the-back-end-bottlenoselabssdkwebapi).

| Property | Default |
| --- | --- |
| `EnableRequestDelegateGenerator`, `EnableConfigurationBindingGenerator` | `true` in every configuration, so minimal APIs and configuration binding pass the NativeAOT analyzers in Debug too |
| `IsEnabledPublishDebugSymbols` | Not set: debug symbols are left out of the published web API. Set to `true` to publish them |
| `PublishDocumentationFile`, `PublishReferencesDocumentationFiles` | `false` |

## bottlenoselabs.Sdk.WebApp

Wraps `Microsoft.NET.Sdk.BlazorWebAssembly`. See [Web apps](web-apps.md#the-front-end-bottlenoselabssdkwebapp).

| Property | Default |
| --- | --- |
| `PublishAot` | Not set: WebAssembly apps can't use NativeAOT. Release publishes are trimmed instead (Blazor's default) |
| `EnableAotAnalyzer`, `EnableTrimAnalyzer` | Not set: Blazor's default, which hides trimming warnings, because the Razor compiler's code for framework components such as `Router` reports false ones |
| `MudBlazorPackageVersion` | The version of the `MudBlazor` package every web app references |
| `OverrideHtmlAssetPlaceholders` | `true`: placeholders in `wwwroot/index.html` are filled in on build |

## bottlenoselabs.Sdk.Game

Wraps `Microsoft.NET.Sdk`. See [Games](games.md).

| Property | Default |
| --- | --- |
| `OutputType` | `Exe` in Debug; `WinExe` in Release, so no console window opens on Windows |
| `TargetFramework` | `net<version>` from the .NET SDK in `global.json`, when the project sets none |
| `InvariantGlobalization` | `true` |
| `GameAssetsDirectory` | `Assets`. Copied next to the executable, as `Assets/`, on build and publish: its `Cooked` folder's contents, and its other files, but never its `Raw` folder. Debug builds record its `Cooked` folder's path, for hot reload |
| `DnaEnginePackageVersion` | The SDK's own version: the version of the `bottlenoselabs.DnaEngine` and `bottlenoselabs.DnaEngine.Editor` packages every game references, which bring `bottlenoselabs.SDL` and `bottlenoselabs.SDL.Ttf` |
| `IsEnabledImGui` | `true`, but `false` in Release: whether the game has ImGui's native library and the C# of the [tools over the game](game-tools.md) |
| `IsEnabledDeveloperCommands` | `true`, but `$(IsEnabledImGui)` in Release: whether the game has its [developer commands and the developer menu](games.md#builds-with-developer-commands) |
| `IsEnabledChecks` | `true`, but `false` in Release: whether the engine [checks](games.md#checks) how the game uses it, and logs what's wrong |
| `IsEnabledGameCodeRules` | Not set: whether the [game code rules](#game-code-rules) check the project |
| `GameIcon` | `icon.png` next to the project, or a neutral game controller icon |
| `ApplicationManifest` | A Windows manifest: per-monitor DPI awareness, long paths, UTF-8 |
| `IsEnabledPlatformPackaging` | `true`: publishing makes `MyGame.app` on macOS and `MyGame.AppDir` on Linux |
| `IsEnabledPublishLicenses` | `true`: publishing puts the [license texts](licenses.md#shipping-a-game) of what's in the game in its `Licenses` folder |
| `GameDisplayName` | `$(Product)` |
| `GameBundleIdentifier` | `com.<company>.<assembly name>` in lowercase, or `com.<assembly name>` when `Company` is not set |
| `GameMinimumMacOSVersion` | `15.0` |
| `GameCameraUsageDescription` | Not set. A game that uses a camera needs it on macOS: what for, as macOS shows when it asks |
| `IsEnabledPublishDebugSymbols` | Not set: debug symbols are left out of the published game. Set to `true` to publish them |
| `IsEnabledRuntimeMarshalling` | Not set: the assembly has `[DisableRuntimeMarshalling]`. Set to `true` to turn runtime marshalling back on |
| `PublishDocumentationFile`, `PublishReferencesDocumentationFiles` | `false` |

### Game code rules

With `IsEnabledGameCodeRules` set to `true`, analyzers in `bottlenoselabs.Sdk.Game.Dna.Framework` keep a game's C# to what doesn't need the garbage collector: structs, ref structs and static classes, UTF-8 text, `Span<T>`, memory from the framework's allocators, and function pointers. Each rule is a warning, which `CI=true` makes an error. Generated code, the arguments of attributes, constants such as `const string`, and the signatures of `Equals` and `GetHashCode` overrides aren't checked.

| Rule | What it finds |
| --- | --- |
| `BLGAME0001` | A class that isn't static. Attributes are allowed |
| `BLGAME0002` | `object` or `dynamic` |
| `BLGAME0003` | A C# string: its type, a literal, an interpolated string, `nameof`, or what a method or property from another assembly gives |
| `BLGAME0004` | An array: its type, `new T[]`, a collection expression that makes one, or a `params` array |
| `BLGAME0005` | A class or interface from `System.Collections`, such as `List<T>` or `Dictionary<TKey, TValue>`, a collection from `System.Collections.Immutable`, such as `ImmutableArray<T>`, and `StringBuilder`. `EqualityComparer<T>` and `Comparer<T>` are allowed |
| `BLGAME0006` | LINQ |
| `BLGAME0007` | A delegate, a lambda, or a method used as a delegate. Function pointers, `delegate*`, are allowed |
| `BLGAME0008` | Boxing: a struct converted to `object` or an interface |
| `BLGAME0009` | `async`, `await`, an iterator with `yield`, or a task |
| `BLGAME0010` | `throw` |
| `BLGAME0011` | `new` of a class |
| `BLGAME0012` | A copy of a struct larger than 16 bytes |

`BLGAME0012` finds copies of structs larger than 16 bytes, the most that x64 Linux and macOS, and every arm64 platform, pass in registers. A copy is a struct that's already somewhere, such as a local, a parameter or a field, being assigned, passed to a parameter without `ref`, `in` or `ref readonly`, returned, or used in `foreach` without `ref`. Making a struct, with `new` or `default`, isn't a copy.

To allow copies of a struct, mark it `[AllowCopy]`, from `bottlenoselabs.Sdk.Game.Dna.Framework.Diagnostics`. For a struct from another assembly, such as `Matrix4x4`, add `[assembly: AllowCopy(typeof(Matrix4x4))]`.
