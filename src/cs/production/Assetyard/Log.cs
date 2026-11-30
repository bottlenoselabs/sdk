// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Writes Assetyard's output: what was built, and errors, with the time, since <c>watch</c> runs for a long time.
/// </summary>
internal static class Log
{
    private static readonly Lock WriteLock = new();

    public static void Info(string message)
    {
        Write(Console.Out, message);
    }

    public static void Error(string message)
    {
        Write(Console.Error, message);
    }

    private static void Write(TextWriter writer, string message)
    {
        lock (WriteLock)
        {
            writer.WriteLine($"{DateTime.Now:HH:mm:ss} {message}");
        }
    }
}
