// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     The SDL_shadercross command line tool, in shadercross/ next to Assetyard: each Assetyard package carries its platform's.
/// </summary>
internal sealed class ShaderCross
{
    private ShaderCross(string path)
    {
        Path = path;
    }

    /// <summary>
    ///     Gets the full path of the tool.
    /// </summary>
    public string Path { get; }

    /// <summary>
    ///     Finds the tool, or logs why it can't. The ASSETYARD_SHADERCROSS environment variable can point to another one.
    /// </summary>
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

        // NuGet doesn't always keep the executable permission when it extracts a package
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

    /// <summary>
    ///     Runs the tool, and returns whether it succeeded, and what it wrote to its error output.
    /// </summary>
    public (bool IsSuccess, string Errors) Run(IEnumerable<string> arguments)
    {
        var startInfo = new ProcessStartInfo(Path)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        // Read both streams to the end, so neither fills up and blocks the tool
        var errorsTask = process.StandardError.ReadToEndAsync();
        _ = process.StandardOutput.ReadToEnd();
        var errors = errorsTask.GetAwaiter().GetResult();
        process.WaitForExit();
        return (process.ExitCode == 0, errors);
    }
}
