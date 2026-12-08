// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Finds bc7enc, the command line tool of <see href="https://github.com/richgel999/bc7enc_rdo">bc7enc_rdo</see>, in bc7enc/ next to
///     Assetyard: each Assetyard package carries its platform's, like SDL_shadercross. Only looked for when there's a texture to compress.
/// </summary>
internal static class Bc7Enc
{
    private const string PathVariable = "ASSETYARD_BC7ENC";

    private static readonly Lazy<string?> LazyPath = new(Find);

    /// <summary>
    ///     Gets the full path of the tool, or null, after logging why, when it isn't there. The ASSETYARD_BC7ENC environment variable can
    ///     point to another one.
    /// </summary>
    public static string? Path => LazyPath.Value;

    private static string? Find()
    {
        var fileName = OperatingSystem.IsWindows() ? "bc7enc.exe" : "bc7enc";
        var path = Environment.GetEnvironmentVariable(PathVariable);
        if (string.IsNullOrEmpty(path))
        {
            path = System.IO.Path.Combine(AppContext.BaseDirectory, "bc7enc", fileName);
        }

        if (!File.Exists(path))
        {
            Log.Error($"bc7enc not found at {path}, and compressed textures need it. In the bottlenoselabs/sdk repository, build it with ext/build-bc7enc.sh.");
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
