// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

internal readonly record struct CrashWatcherSettings(
    int ProcessId,
    long StartTimestamp,
    bool IsEnabledDialog,
    string? LogFilePath)
{
    public const string Variable = "BOTTLENOSELABS_DNAENGINE_CRASH_WATCHER";

    private const char Separator = '|';
    private const int PartCount = 4;

    public string Format()
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{ProcessId}{Separator}{StartTimestamp}{Separator}{(IsEnabledDialog ? 1 : 0)}{Separator}{LogFilePath}");
    }

    public static bool TryParse(string text, out CrashWatcherSettings settings)
    {
        settings = default;
        var parts = text.Split(Separator, PartCount);
        if (parts.Length != PartCount ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var processId) ||
            !long.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var startTimestamp) ||
            parts[2] is not ("0" or "1"))
        {
            return false;
        }

        settings = new CrashWatcherSettings(processId, startTimestamp, parts[2] == "1", parts[3].Length == 0 ? null : parts[3]);
        return true;
    }
}
