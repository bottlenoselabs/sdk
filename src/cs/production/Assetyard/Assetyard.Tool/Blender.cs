// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Finds <see href="https://www.blender.org">Blender</see>, which cooks models. Unlike SDL_shadercross, Assetyard's packages
///     don't carry it: it's large, and whoever makes the models has it. Only looked for when there's a model to cook.
/// </summary>
internal static class Blender
{
    private const string PathVariable = "ASSETYARD_BLENDER";

    private static readonly Lazy<string?> LazyPath = new(Find);

    /// <summary>
    ///     Gets the full path of Blender, or null, after logging why, when there's none.
    /// </summary>
    public static string? Path => LazyPath.Value;

    private static string? Find()
    {
        var configuredPath = Environment.GetEnvironmentVariable(PathVariable);
        if (!string.IsNullOrEmpty(configuredPath))
        {
            if (File.Exists(configuredPath))
            {
                return configuredPath;
            }

            Log.Error($"Blender not found at {configuredPath}, from the {PathVariable} environment variable.");
            return null;
        }

        var path = Candidates().FirstOrDefault(File.Exists);
        if (path == null)
        {
            Log.Error($"Blender not found, and models need it. Install it from https://www.blender.org, or set the {PathVariable} environment variable to its executable.");
        }

        return path;
    }

    // PATH first, then where Blender's installers put it
    private static IEnumerable<string> Candidates()
    {
        var fileName = OperatingSystem.IsWindows() ? "blender.exe" : "blender";
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(System.IO.Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var folder in folders)
        {
            yield return System.IO.Path.Combine(folder, fileName);
        }

        if (OperatingSystem.IsMacOS())
        {
            yield return "/Applications/Blender.app/Contents/MacOS/Blender";
        }
        else if (OperatingSystem.IsWindows())
        {
            // Blender Foundation\Blender 5.3\blender.exe: one folder per version, the newest first
            var foundation = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Blender Foundation");
            if (Directory.Exists(foundation))
            {
                foreach (var folder in Directory.EnumerateDirectories(foundation, "Blender *").OrderByDescending(GetVersion))
                {
                    yield return System.IO.Path.Combine(folder, fileName);
                }
            }
        }
    }

    private static Version GetVersion(string folder)
    {
        return Version.TryParse(System.IO.Path.GetFileName(folder)["Blender ".Length..], out var version) ? version : new Version();
    }
}
