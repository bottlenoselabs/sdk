// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Runs the command line tools that cook assets.
/// </summary>
internal static class Tool
{
    /// <summary>
    ///     Runs a tool, and returns whether it succeeded, and what it wrote to its output and its error output.
    /// </summary>
    public static (bool IsSuccess, string Output, string Errors) Run(
        string path,
        IEnumerable<string> arguments,
        string? workingFolder = null,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var startInfo = new ProcessStartInfo(path)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            WorkingDirectory = workingFolder ?? string.Empty
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment ?? new Dictionary<string, string>())
        {
            startInfo.Environment[name] = value;
        }

        using var process = Process.Start(startInfo)!;
        // Read both streams to the end, so neither fills up and blocks the tool
        var errorsTask = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        var errors = errorsTask.GetAwaiter().GetResult();
        process.WaitForExit();
        return (process.ExitCode == 0, output, errors);
    }
}
