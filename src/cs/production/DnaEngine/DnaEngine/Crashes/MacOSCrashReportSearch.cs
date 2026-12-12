// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine;

internal sealed class MacOSCrashReportSearch
{
    public const string Extension = ".ips";

    private static readonly TimeSpan CountedTimeTolerance = TimeSpan.FromSeconds(5);

    private readonly Dictionary<string, long> _lengths = [];
    private readonly HashSet<string> _others = [];
    private readonly Dictionary<string, string> _earlierCrashes = [];
    private long _earlierCrashTimestamp;

    public static string UserReportsDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Library",
        "Logs",
        "DiagnosticReports");

    public required string ReportsDirectory { get; init; }

    public required int ProcessId { get; init; }

    public required string? ProcessName { get; init; }

    public required DateTime StartTime { get; init; }

    public required DateTime EndTime { get; init; }

    public TimeSpan SearchTime { get; init; } = TimeSpan.FromMinutes(1);

    public TimeSpan PollTime { get; init; } = TimeSpan.FromMilliseconds(250);

    public TimeSpan EarlierCrashTime { get; init; } = TimeSpan.FromSeconds(3);

    public MacOSCrashReport? Find()
    {
        var searchStart = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(searchStart) < SearchTime)
        {
            Thread.Sleep(PollTime);
            if (Look() is { } report)
            {
                return report;
            }
        }

        return null;
    }

    private MacOSCrashReport? Look()
    {
        var isBeingWritten = false;
        foreach (var file in GetChangedReports())
        {
            if (file.Name is ['.', ..])
            {
                isBeingWritten |= IsBeingWrittenForProcess(file.Name);
                continue;
            }

            if (_others.Contains(file.Path) || _earlierCrashes.ContainsKey(file.Path))
            {
                continue;
            }

            if (file.CreationTime < StartTime)
            {
                AddEarlierCrash(file);
                continue;
            }

            var isWritten = file.Length > 0 && _lengths.TryGetValue(file.Path, out var previousLength) && previousLength == file.Length;
            _lengths[file.Path] = file.Length;
            if (!isWritten)
            {
                continue;
            }

            var text = ReadAllText(file.Path);
            var crash = text == null ? null : CrashEvidence.DescribeMacOSCrashReport(text, ProcessId);
            if (crash != null)
            {
                return new MacOSCrashReport { Path = file.Path, Crash = crash, IsOfEarlierCrash = false };
            }

            _ = _others.Add(file.Path);
        }

        return isBeingWritten ? null : TakeEarlierCrash();
    }

    private bool IsBeingWrittenForProcess(string fileName)
    {
        return ProcessName != null
            && fileName.AsSpan(1).StartsWith(ProcessName, StringComparison.Ordinal)
            && fileName.AsSpan(1 + ProcessName.Length) is ['-', ..];
    }

    private void AddEarlierCrash(ChangedReport file)
    {
        if (ProcessName == null || file.LastWriteTime < EndTime - CountedTimeTolerance)
        {
            return;
        }

        var text = ReadAllText(file.Path);
        var crash = text == null ? null : CrashEvidence.DescribeMacOSCrashReport(text, ProcessName);
        if (crash == null)
        {
            _ = _others.Add(file.Path);
            return;
        }

        if (_earlierCrashes.Count == 0)
        {
            _earlierCrashTimestamp = Stopwatch.GetTimestamp();
        }

        _earlierCrashes.Add(file.Path, crash);
    }

    private MacOSCrashReport? TakeEarlierCrash()
    {
        if (_earlierCrashes.Count != 1 || Stopwatch.GetElapsedTime(_earlierCrashTimestamp) < EarlierCrashTime)
        {
            return null;
        }

        var (path, crash) = _earlierCrashes.First();
        return new MacOSCrashReport { Path = path, Crash = crash, IsOfEarlierCrash = true };
    }

    private ChangedReport[] GetChangedReports()
    {
        try
        {
            return new DirectoryInfo(ReportsDirectory)
                .GetFiles("*" + Extension)
                .Where(file => file.LastWriteTimeUtc >= StartTime)
                .Select(static file => new ChangedReport(file))
                .ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static string? ReadAllText(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private readonly struct ChangedReport(FileInfo file)
    {
        public string Path { get; } = file.FullName;

        public string Name { get; } = file.Name;

        public DateTime CreationTime { get; } = file.CreationTimeUtc;

        public DateTime LastWriteTime { get; } = file.LastWriteTimeUtc;

        public long Length { get; } = file.Length;
    }
}
