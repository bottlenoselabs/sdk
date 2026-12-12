// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Reflection;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

internal static class Games
{
    public static string RepositoryPath { get; } = FindRepository();

    private static readonly Lazy<string> CookedTestShaders = new(() => Cook("src/cs/tests/DnaEngine.Testing.Tests.Game"));
    private static readonly Lazy<string> CookedExamples = new(() => Cook("src/cs/examples/SDL.Gpu"));
    private static readonly Lazy<string> CookedFont = new(CookFontProject);
    private static readonly Lazy<string> CookedOutpost = new(() => Cook("src/cs/games/Outpost"));
    private static readonly Lazy<string> CookedMetropolis = new(() => Cook("src/cs/games/Metropolis"));

    private static bool HasDummyDriver => Environment.GetEnvironmentVariable("SDL_VIDEODRIVER") == "dummy";

    public static GameDriver StartTestGame(string drawing = "renderer", TimeSpan? timeout = null)
    {
        if (drawing == "gpu")
        {
            SkipWithoutGpu();
        }

        var options = new GameDriverOptions { Arguments = [drawing], Timeout = timeout ?? TimeSpan.FromMinutes(1) };
        return GameDriver.Start(GetPath("DnaEngine.Testing.Tests.Game"), options);
    }

    public static string GetPath(string name)
    {
        var path = GetAssemblyPath(name);
        Assert.SkipUnless(HasNativeLibrary(path, "SDL3") || HasDummyDriver, "Needs the native SDL library: run ext/build-sdl.sh");
        return path;
    }

    public static string GetAssemblyPath(string name)
    {
        return typeof(Games).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == name).Value!;
    }

    public static bool HasNativeLibrary(string gamePath, string name)
    {
        return Directory.EnumerateFiles(Path.GetDirectoryName(gamePath)!, $"*{name}*")
            .Any(path => Path.GetExtension(path) is ".dylib" or ".so" or ".dll");
    }

    public static string CookTestShader(string name)
    {
        SkipWithoutShaderCross();
        return Path.Combine(CookedTestShaders.Value, "Shaders", name + ".shader");
    }

    public static void CookExamples()
    {
        SkipWithoutShaderCross();
        _ = CookedExamples.Value;
    }

    public static string CookFont()
    {
        Assert.SkipUnless(
            Directory.Exists(Path.Combine(Path.GetDirectoryName(GetAssemblyPath("Assetyard"))!, "msdf-atlas-gen")),
            "Needs msdf-atlas-gen: run ext/build-msdf.sh");
        return CookedFont.Value;
    }

    public static void CookOutpost()
    {
        SkipWithoutShaderCross();
        _ = CookFont();
        _ = CookedOutpost.Value;
    }

    public static void CookMetropolis()
    {
        SkipWithoutShaderCross();
        _ = CookedMetropolis.Value;
    }

    private static string CookFontProject()
    {
        var project = Path.Combine(AppContext.BaseDirectory, "TextAssets");
        var rawFonts = Path.Combine(project, "Assets", "Raw", "Fonts");
        Directory.CreateDirectory(rawFonts);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Assets", "KenVectorFuture.ttf"), Path.Combine(rawFonts, "KenVectorFuture.ttf"), overwrite: true);
        return Cook(project);
    }

    private static void SkipWithoutShaderCross()
    {
        Assert.SkipUnless(
            Directory.Exists(Path.Combine(Path.GetDirectoryName(GetAssemblyPath("Assetyard"))!, "shadercross")),
            "Needs SDL_shadercross: run ext/build-shadercross.sh");
    }

    private static string Cook(string projectPath)
    {
        var project = Path.Combine(RepositoryPath, projectPath);
        using var process = Process.Start(new ProcessStartInfo("dotnet", [GetAssemblyPath("Assetyard"), "cook", project]) { RedirectStandardError = true })!;
        var errors = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, errors);
        return Path.Combine(project, "Assets/Cooked");
    }

    private static string FindRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "global.json")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("The tests aren't in the repository.");
        }

        return folder.FullName;
    }

    public static void SkipWithoutGpu()
    {
        var hasGpu = !HasDummyDriver && Environment.GetEnvironmentVariable("CI") == null;
        Assert.SkipUnless(hasGpu, "Needs a GPU");
    }
}
