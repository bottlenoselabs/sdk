// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe partial class CrashWatcher
{
    public const int WrongSettingsExitCode = 2;

    private const int MaximumTailLineCount = 20;
    private const int MaximumTailLineLength = 500;
    private const int BufferSize = 4096;
    private const uint WindowsSynchronize = 0x00100000;
    private const uint WindowsQueryLimitedInformation = 0x1000;
    private const uint WindowsStillActive = 259;

    private static readonly TimeSpan PassOnTime = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ExitTime = TimeSpan.FromSeconds(10);

    public static int Watch(string settingsText, string product)
    {
        Environment.SetEnvironmentVariable(CrashWatcherSettings.Variable, null);
        if (!CrashWatcherSettings.TryParse(settingsText, out var settings))
        {
            return WrongSettingsExitCode;
        }

        var startTime = DateTime.UtcNow;
        using var interrupt = IgnoreSignal(PosixSignal.SIGINT);
        using var hangUp = IgnoreSignal(PosixSignal.SIGHUP);
        using var quit = IgnoreSignal(PosixSignal.SIGQUIT);
        var gameProcess = OperatingSystem.IsWindows()
            ? OpenProcess(WindowsSynchronize | WindowsQueryLimitedInformation, 0, (uint)settings.ProcessId)
            : 0;
        try
        {
            var tail = new TextTail(MaximumTailLineCount, MaximumTailLineLength);
            var passingOn = OperatingSystem.IsWindows() ? null : StartPassingOnStandardError(tail);
            var told = ReadStandardInput();
            var endTime = DateTime.UtcNow;
            _ = passingOn?.Join(PassOnTime);
            if (told == ExitedMessage)
            {
                return 0;
            }

            if (told.StartsWith(ExceptionMessage + "\n", StringComparison.Ordinal))
            {
                ShowDialog(settings, product, told[(ExceptionMessage.Length + 1)..]);
                return 0;
            }

            var lines = tail.GetLines();
            var crash = CrashEvidence.FindDotNetMessage(lines);
            uint? exitCode = null;
            MacOSCrashReport? crashReport = null;
            _ = WindowsCrash.TryRead(told, out var windowsCrash);
            if (OperatingSystem.IsWindows())
            {
                exitCode = WaitForExitCode(gameProcess);
                crash ??= windowsCrash != null ? CrashEvidence.DescribeWindowsCrash(windowsCrash) : null;
                crash ??= exitCode is { } code ? CrashEvidence.DescribeWindowsExitCode(code) : null;
            }
            else if (OperatingSystem.IsMacOS())
            {
                crashReport = new MacOSCrashReportSearch
                {
                    ReportsDirectory = MacOSCrashReportSearch.UserReportsDirectory,
                    ProcessId = settings.ProcessId,
                    ProcessName = Path.GetFileName(Environment.ProcessPath),
                    StartTime = startTime,
                    EndTime = endTime
                }.Find();
                crash ??= crashReport?.Crash;
            }

            var stack = windowsCrash?.Frames ?? [];
            var ending = GetEnding(crash, exitCode, DescribeCrashReport(settings, crashReport), stack, lines);
            WriteToLogFile(settings, ending, isCrash: crash != null);
            if (crash != null)
            {
                ShowDialog(settings, product, crash);
            }

            return 0;
        }
        finally
        {
            if (gameProcess != 0)
            {
                _ = CloseHandle(gameProcess);
            }
        }
    }

    private static PosixSignalRegistration? IgnoreSignal(PosixSignal signal)
    {
        return OperatingSystem.IsWindows() ? null : PosixSignalRegistration.Create(signal, static context => context.Cancel = true);
    }

    private static string ReadStandardInput()
    {
        try
        {
            using var reader = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (IOException)
        {
            return string.Empty;
        }
    }

    private static Thread StartPassingOnStandardError(TextTail tail)
    {
        var thread = new Thread(() => PassOnStandardError(tail)) { IsBackground = true, Name = "Passes on stderr" };
        thread.Start();
        return thread;
    }

    private static void PassOnStandardError(TextTail tail)
    {
        try
        {
            using var handle = new SafeFileHandle(PassedOnStandardError, ownsHandle: true);
            using var input = new FileStream(handle, FileAccess.Read, bufferSize: 0);
            using var output = Console.OpenStandardError();
            var buffer = new byte[BufferSize];
            while (true)
            {
                var count = input.Read(buffer);
                if (count == 0)
                {
                    return;
                }

                tail.Add(buffer.AsSpan(0, count));
                output.Write(buffer, 0, count);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
    }

    private static uint? WaitForExitCode(nint gameProcess)
    {
        if (gameProcess == 0)
        {
            return null;
        }

        _ = WaitForSingleObject(gameProcess, (uint)ExitTime.TotalMilliseconds);
        uint exitCode;
        return GetExitCodeProcess(gameProcess, &exitCode) && exitCode != WindowsStillActive ? exitCode : null;
    }

    private static string? DescribeCrashReport(CrashWatcherSettings settings, MacOSCrashReport? crashReport)
    {
        if (crashReport == null)
        {
            return null;
        }

        var copyName = CopyCrashReport(settings, crashReport.Path);
        if (!crashReport.IsOfEarlierCrash)
        {
            return copyName == null ? null : $"The crash report of macOS is next to this file: {copyName}";
        }

        const string counted = "macOS kept no report of this crash, because it has as many of this application as it keeps. It counted the crash on its report of an earlier one";
        return copyName == null ? $"{counted}." : $"{counted}, which is next to this file: {copyName}";
    }

    private static string? CopyCrashReport(CrashWatcherSettings settings, string crashReportPath)
    {
        if (settings.LogFilePath == null)
        {
            return null;
        }

        var copyPath = Path.ChangeExtension(settings.LogFilePath, MacOSCrashReportSearch.Extension);
        try
        {
            File.Copy(crashReportPath, copyPath, overwrite: true);
            return Path.GetFileName(copyPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string GetEnding(
        string? crash,
        uint? exitCode,
        string? crashReport,
        ImmutableArray<WindowsCrashFrame> stack,
        IReadOnlyList<string> lines)
    {
        var ending = new StringBuilder();
        if (crash != null)
        {
            ending.Append("The application crashed. ").Append(crash);
        }
        else if (exitCode is { } code)
        {
            ending.Append(CultureInfo.InvariantCulture, $"The application ended with the exit code {code}, without saying how.");
        }
        else
        {
            ending.Append("The application ended without saying how.");
        }

        if (crashReport != null)
        {
            ending.Append('\n').Append(crashReport);
        }

        if (stack.Length > 0)
        {
            ending.Append("\nThe stack of the thread that crashed:");
            foreach (var frame in stack)
            {
                ending.Append('\n').Append(frame.Describe());
            }
        }

        if (lines.Count > 0)
        {
            ending.Append("\nThe last lines that it wrote to stderr:");
            foreach (var line in lines)
            {
                ending.Append('\n').Append(line);
            }
        }

        return ending.ToString();
    }

    private static void WriteToLogFile(
        CrashWatcherSettings settings,
        string ending,
        bool isCrash)
    {
        if (settings.LogFilePath == null)
        {
            return;
        }

        try
        {
            using var logFile = LogFile.OpenToAppend(settings.LogFilePath, settings.StartTimestamp);
            logFile.WriteEnding(isCrash ? LogLevel.Critical : LogLevel.Warning, ending);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void ShowDialog(
        CrashWatcherSettings settings,
        string product,
        string error)
    {
        if (settings.IsEnabledDialog)
        {
            _ = CrashDialog.TryShow(product, CrashDialog.GetMessage(product, error, settings.LogFilePath, isClosed: true), settings.LogFilePath);
        }
    }

    [LibraryImport("kernel32.dll", EntryPoint = "OpenProcess")]
    private static partial nint OpenProcess(
        uint desiredAccess,
        int inheritHandle,
        uint processId);

    [LibraryImport("kernel32.dll", EntryPoint = "WaitForSingleObject")]
    private static partial uint WaitForSingleObject(nint handle, uint milliseconds);

    [LibraryImport("kernel32.dll", EntryPoint = "GetExitCodeProcess")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(nint process, uint* exitCode);

    [LibraryImport("kernel32.dll", EntryPoint = "CloseHandle")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
