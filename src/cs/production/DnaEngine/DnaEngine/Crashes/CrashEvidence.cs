// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

internal static class CrashEvidence
{
    private const uint WindowsErrorSeverity = 0xC0000000;
    private const uint WindowsTerminatedExitCode = 0xFFFFFFFF;
    private const uint WindowsBreakpoint = 0x80000003;
    private const uint WindowsControlCExit = 0xC000013A;
    private const ulong WindowsAccessRead = 0;
    private const ulong WindowsAccessWrite = 1;
    private const ulong WindowsAccessExecute = 8;
    private const string ProcessTerminated = "Process terminated.";

    private static readonly string[] DotNetMessages = ["Stack overflow.", ProcessTerminated, "Unhandled exception.", "Fatal error."];

    public static string? DescribeWindowsExitCode(uint exitCode)
    {
        var name = exitCode switch
        {
            WindowsCrash.AccessViolation => "An access violation",
            WindowsCrash.InPageError => "A page of memory that couldn't be loaded",
            0xC0000096 => "A privileged instruction",
            0xE06D7363 => "A C++ exception",
            0xC00000FD => "A stack overflow",
            0xC0000409 => "A fail fast, or a stack buffer overrun",
            0xC000001D => "An illegal instruction",
            0xC0000094 => "An integer divided by zero",
            0xC0000374 => "A damaged heap",
            0xE0434352 => "A .NET exception",
            0x80131623 => "A fail fast of .NET",
            WindowsBreakpoint => "A breakpoint",
            WindowsControlCExit => null,
            _ when (exitCode & WindowsErrorSeverity) == WindowsErrorSeverity && exitCode != WindowsTerminatedExitCode => "An exception",
            _ => null
        };

        return name == null ? null : string.Create(CultureInfo.InvariantCulture, $"{name} (0x{exitCode:X8}).");
    }

    public static string DescribeWindowsCrash(WindowsCrash crash)
    {
        var description = DescribeWindowsExitCode(crash.Code) ?? string.Create(CultureInfo.InvariantCulture, $"An exception (0x{crash.Code:X8}).");
        if (crash.AccessKind is not { } accessKind || crash.AccessAddress is not { } accessAddress)
        {
            return description;
        }

        var access = accessKind switch
        {
            WindowsAccessRead => "reading",
            WindowsAccessWrite => "writing",
            WindowsAccessExecute => "executing",
            _ => "at"
        };

        return string.Create(CultureInfo.InvariantCulture, $"{description.AsSpan(0, description.Length - 1)}, {access} address 0x{accessAddress:X16}.");
    }

    public static string? DescribeMacOSCrashReport(string text, int processId)
    {
        return FindNumber(text, "\"pid\"") == processId ? DescribeMacOSCrashReport(text) : null;
    }

    public static string? DescribeMacOSCrashReport(string text, string processName)
    {
        return FindValue(text, "\"procName\"", "\"procName\"") == processName ? DescribeMacOSCrashReport(text) : null;
    }

    private static string DescribeMacOSCrashReport(string text)
    {
        var indicator = FindValue(text, "\"termination\"", "\"indicator\"");
        var type = FindValue(text, "\"exception\"", "\"type\"");
        var signal = FindValue(text, "\"exception\"", "\"signal\"");
        var cause = string.Join(", ", new[] { type, signal }.Where(static value => value != null));
        return (indicator, cause.Length) switch
        {
            (null, 0) => "It crashed.",
            (null, _) => $"It crashed ({cause}).",
            (_, 0) => $"{indicator}.",
            _ => $"{indicator} ({cause})."
        };
    }

    public static string? FindDotNetMessage(IReadOnlyList<string> lines)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            foreach (var message in DotNetMessages)
            {
                if (!line.StartsWith(message, StringComparison.Ordinal))
                {
                    continue;
                }

                var isFollowedByReason = message == ProcessTerminated && line.Length == message.Length && i + 1 < lines.Count;
                return isFollowedByReason ? $"{line} {lines[i + 1].Trim()}" : line;
            }
        }

        return null;
    }

    private static long? FindNumber(string text, string key)
    {
        var index = text.IndexOf(key, StringComparison.Ordinal);
        if (index < 0)
        {
            return null;
        }

        var position = SkipSeparator(text, index + key.Length);
        var start = position;
        while (position < text.Length && char.IsAsciiDigit(text[position]))
        {
            position++;
        }

        return long.TryParse(text.AsSpan(start, position - start), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    private static string? FindValue(
        string text,
        string objectKey,
        string key)
    {
        var objectIndex = text.IndexOf(objectKey, StringComparison.Ordinal);
        if (objectIndex < 0)
        {
            return null;
        }

        var lineEnd = text.IndexOf('\n', objectIndex, StringComparison.Ordinal);
        var line = text.AsSpan(objectIndex, (lineEnd < 0 ? text.Length : lineEnd) - objectIndex);
        var keyIndex = line.IndexOf(key, StringComparison.Ordinal);
        if (keyIndex < 0)
        {
            return null;
        }

        var position = SkipSeparator(line, keyIndex + key.Length);
        if (position >= line.Length || line[position] != '"')
        {
            return null;
        }

        var value = line[(position + 1)..];
        var end = value.IndexOf('"');
        return end <= 0 ? null : value[..end].ToString();
    }

    private static int SkipSeparator(ReadOnlySpan<char> text, int position)
    {
        while (position < text.Length && text[position] is ' ' or ':')
        {
            position++;
        }

        return position;
    }
}
