// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

internal sealed class ShaderCross
{
    private ShaderCross(string path)
    {
        Path = path;
    }

    public string Path { get; }

    public static ShaderCross? Find()
    {
        var fileName = OperatingSystem.IsWindows() ? "shadercross.exe" : "shadercross";
        var path = Environment.GetEnvironmentVariable("ASSETYARD_SHADERCROSS");
        if (string.IsNullOrEmpty(path))
        {
            path = System.IO.Path.Combine(AppContext.BaseDirectory, "shadercross", fileName);
        }

        if (!File.Exists(path))
        {
            Log.Error($"SDL_shadercross not found at {path}. In the bottlenoselabs/sdk repository, build it with ext/build-shadercross.sh.");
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

        return new ShaderCross(path);
    }

    public (bool IsSuccess, string Errors) Run(IEnumerable<string> arguments)
    {
        var (isSuccess, _, errors) = Tool.Run(Path, arguments);
        return (isSuccess, errors);
    }
}
