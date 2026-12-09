// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

internal static class MsdfAtlasGen
{
    private const string PathVariable = "ASSETYARD_MSDF_ATLAS_GEN";

    private static readonly Lazy<string?> LazyPath = new(Find);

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
