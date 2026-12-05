// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Finds the <see href="https://github.com/Chlumsky/msdf-atlas-gen">msdf-atlas-gen</see> command line tool, in msdf-atlas-gen/ next
///     to Assetyard: each Assetyard package carries its platform's, like SDL_shadercross. Only looked for when there's a font to cook.
/// </summary>
internal static class MsdfAtlasGen
{
    private const string PathVariable = "ASSETYARD_MSDF_ATLAS_GEN";

    private static readonly Lazy<string?> LazyPath = new(Find);

    /// <summary>
    ///     Gets the full path of the tool, or null, after logging why, when it isn't there. The ASSETYARD_MSDF_ATLAS_GEN environment
    ///     variable can point to another one.
    /// </summary>
    public static string? Path => LazyPath.Value;

    private static string? Find()
    {
        var fileName = OperatingSystem.IsWindows() ? "msdf-atlas-gen.exe" : "msdf-atlas-gen";
        var path = Environment.GetEnvironmentVariable(PathVariable);
        if (string.IsNullOrEmpty(path))
        {
            path = System.IO.Path.Combine(AppContext.BaseDirectory, "msdf-atlas-gen", fileName);
        }

        if (!File.Exists(path))
        {
            Log.Error($"msdf-atlas-gen not found at {path}, and fonts need it. In the bottlenoselabs/sdk repository, build it with ext/build-msdf.sh.");
            return null;
        }

        // NuGet doesn't always keep the executable permission when it extracts a package
        if (!OperatingSystem.IsWindows())
        {
            var mode = File.GetUnixFileMode(path);
            if ((mode & UnixFileMode.UserExecute) == 0)
            {
                File.SetUnixFileMode(path, mode | UnixFileMode.UserExecute);
            }
        }

        return path;
    }
}
