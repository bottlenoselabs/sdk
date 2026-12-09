// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text.Json;

namespace bottlenoselabs.Assetyard;

internal static class Log
{
    private static readonly Lock WriteLock = new();

    public static bool IsJson { get; set; }

    public static void Info(string message)
    {
        Write(Console.Out, message, new LogEvent("message", Message: message));
    }

    public static void Error(string message)
    {
        Write(Console.Error, message, new LogEvent("message", Message: message, IsError: true));
    }

    public static void Cooking(AssetProject project, string rawPath)
    {
        Write(Console.Out, null, Create("cooking", project, rawPath));
    }

    public static void Cooked(
        AssetProject project,
        string rawPath,
        string cooked,
        string? warnings = null)
    {
        var text = $"{project.Relative(rawPath)} -> {cooked}";
        Write(Console.Out, warnings == null ? text : $"{text}\n{warnings}", Create("cooked", project, rawPath) with { Message = warnings });
    }

    public static void Unchanged(
        AssetProject project,
        string rawPath,
        bool isOnlyJson = false)
    {
        Write(Console.Out, isOnlyJson ? null : $"{project.Relative(rawPath)}: unchanged", Create("unchanged", project, rawPath));
    }

    public static void Failed(
        AssetProject project,
        string rawPath,
        string reason)
    {
        Write(
            Console.Error,
            $"{project.Relative(rawPath)}: failed\n{reason}",
            Create("failed", project, rawPath) with { Message = reason, IsError = true });
    }

    public static void Deleted(
        AssetProject project,
        string rawPath,
        string cooked)
    {
        Write(Console.Out, $"{project.Relative(rawPath)}: deleted, so its cooked {cooked} too", Create("deleted", project, rawPath));
    }

    public static void Ready()
    {
        Write(Console.Out, null, new LogEvent("ready"));
    }

    private static LogEvent Create(
        string type,
        AssetProject project,
        string rawPath)
    {
        return new LogEvent(type, rawPath, project.Relative(rawPath).Replace('\\', '/'));
    }

    private static void Write(
        TextWriter writer,
        string? text,
        LogEvent logEvent)
    {
        lock (WriteLock)
        {
            if (IsJson)
            {
                Console.Out.WriteLine(JsonSerializer.Serialize(logEvent, LogJsonContext.Default.LogEvent));
            }
            else if (text != null)
            {
                writer.WriteLine($"{DateTime.Now:HH:mm:ss} {text}");
            }
        }
    }
}
