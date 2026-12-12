// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class CrashWatcherTests : IDisposable
{
    private const string WithoutSayingHow = "without saying how.";

    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"dnaengine-crashes-{Guid.NewGuid():N}");
    private int _processId;

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void ANativeCrashIsInTheLogFile()
    {
        var (exitCode, standardError) = Run("crash-natively");

        Assert.NotEqual(0, exitCode);
        Assert.Contains("This game crashes in native code.", standardError, StringComparison.Ordinal);
        if (OperatingSystem.IsLinux())
        {
            var lines = WaitForMessage(@"warn DnaEngine: The application ended without saying how\.");
            Assert.Contains("    This game crashes in native code.", lines);
            return;
        }

        var crash = OperatingSystem.IsWindows()
            ? @"An access violation \(0xC0000005\)\."
            : @"Segmentation fault: 11 \(EXC_BAD_ACCESS, SIGSEGV\)\.";
        WaitForMessage($@"crit DnaEngine: The application crashed\. {crash}");
        if (OperatingSystem.IsMacOS())
        {
            Assert.True(File.Exists(Path.ChangeExtension(GetLogFilePath(), ".ips")));
        }
    }

    [Fact]
    public void ACrashOnAThreadThatNativeCodeMadeIsInTheLogFileWithItsStackOnWindows()
    {
        var (exitCode, standardError) = Run("crash-on-native-thread");

        Assert.NotEqual(0, exitCode);
        Assert.Contains("This game crashes on a native thread.", standardError, StringComparison.Ordinal);
        if (OperatingSystem.IsLinux())
        {
            WaitForMessage(@"warn DnaEngine: The application ended without saying how\.");
            return;
        }

        if (OperatingSystem.IsMacOS())
        {
            WaitForMessage(@"crit DnaEngine: The application crashed\. Segmentation fault: 11 \(EXC_BAD_ACCESS, SIGSEGV\)\.");
            return;
        }

        var lines = WaitForMessage(
            @"crit DnaEngine: The application crashed\. An access violation \(0xC0000005\), reading address 0x[0-9A-F]{16}\.");
        var log = string.Join('\n', lines);
        var stackStart = Array.IndexOf(lines, "    The stack of the thread that crashed:");
        Assert.True(stackStart >= 0, log);
        var stack = lines[(stackStart + 1)..].TakeWhile(static line => line.StartsWith("    ", StringComparison.Ordinal)).ToArray();
        Assert.True(stack.Length >= 3, log);
        Assert.Matches(new Regex(@"^    ntdll\.dll\+0x[0-9A-F]+$", RegexOptions.IgnoreCase), stack[0]);
        Assert.Contains(stack, static line => Regex.IsMatch(line, @"^    kernel32\.dll\+0x[0-9A-F]+$", RegexOptions.IgnoreCase));
        Assert.DoesNotContain(stack, static line => line.Contains("kernelbase", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void FailFastIsInTheLogFile()
    {
        var (exitCode, _) = Run("fail-fast");

        Assert.NotEqual(0, exitCode);
        var crash = OperatingSystem.IsWindows() ? ".+" : @"Process terminated\. This game fails fast\.";
        WaitForMessage($@"crit DnaEngine: The application crashed\. {crash}");
    }

    [Fact]
    public void AnExceptionOnAnotherThreadEndsTheGameAndIsInTheLogFile()
    {
        var (exitCode, standardError) = Run("throw-on-other-thread");

        Assert.Equal(70, exitCode);
        Assert.Contains("Unhandled exception. System.NotSupportedException: This game throws on another thread.", standardError, StringComparison.Ordinal);
        var lines = WaitForMessage(@"crit DnaEngine: Unhandled exception\. The application ends\.");
        Assert.Contains("    System.NotSupportedException: This game throws on another thread.", lines);
        AssertWatcherWroteNothing();
    }

    [Fact]
    public void AGameThatExitsLeavesTheLogFileAsItIs()
    {
        var (exitCode, _) = Run("exit 3");

        Assert.Equal(3, exitCode);
        WaitForMessage(@"info DnaEngine: The application exited\.");
        AssertWatcherWroteNothing();
    }

    [Fact]
    public void AGameThatIsKilledEndedWithoutSayingHow()
    {
        using var process = Start();
        var standardError = ReadOutput(process);
        WaitForMessage(@"info DnaEngine: Display 1: .+");
        process.Kill();

        WaitForEnd(process, standardError);
        WaitForMessage(@"warn DnaEngine: The application ended( with the exit code \d+,)? without saying how\.");
    }

    private static StringBuilder ReadOutput(Process process)
    {
        var standardError = new StringBuilder();
        process.ErrorDataReceived += (_, e) =>
        {
            lock (standardError)
            {
                standardError.AppendLine(e.Data);
            }
        };
        process.OutputDataReceived += static (_, _) => { };
        process.BeginErrorReadLine();
        process.BeginOutputReadLine();
        return standardError;
    }

    private static string WaitForEnd(Process process, StringBuilder standardError)
    {
        Assert.True(process.WaitForExit(Timeout));
        process.WaitForExit();
        lock (standardError)
        {
            return standardError.ToString();
        }
    }

    private (int ExitCode, string StandardError) Run(string command)
    {
        using var process = Start("--command", command);
        _processId = process.Id;
        var standardError = WaitForEnd(process, ReadOutput(process));
        return (process.ExitCode, standardError);
    }

    private Process Start(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(Games.GetPath("DnaEngine.Testing.Tests.Game"));
        startInfo.ArgumentList.Add("renderer");
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment.Remove("BOTTLENOSELABS_DNAENGINE_TEST_PIPE");
        startInfo.Environment.Remove("BOTTLENOSELABS_DNAENGINE_RECORD_INPUT");
        startInfo.Environment.Remove("BOTTLENOSELABS_DNAENGINE_REPLAY_INPUT");
        startInfo.Environment.Remove("BOTTLENOSELABS_DNAENGINE_CRASH_WATCHER");
        startInfo.Environment["BOTTLENOSELABS_DNAENGINE_HIDDEN"] = "1";
        startInfo.Environment["DNAENGINE_TESTS_LOG_DIRECTORY"] = _directory;
        return Process.Start(startInfo)!;
    }

    private string GetLogFilePath()
    {
        return Directory.Exists(_directory) ? Directory.EnumerateFiles(_directory, "*.log").SingleOrDefault() ?? string.Empty : string.Empty;
    }

    private string[] WaitForMessage(string pattern)
    {
        var start = Stopwatch.GetTimestamp();
        string[] lines;
        do
        {
            lines = ReadLines();
            if (lines.Any(line => Regex.IsMatch(line, $@"^\d\d:\d\d:\d\d\.\d\d\d {pattern}$")))
            {
                return lines;
            }

            Thread.Sleep(100);
        }
        while (Stopwatch.GetElapsedTime(start) < Timeout && !lines.Any(static line => line.Contains(WithoutSayingHow, StringComparison.Ordinal)));

        SkipWhenMacOSKeptNoCrashReport(lines);
        Assert.Fail($"The log file has no message like '{pattern}':\n{string.Join('\n', lines)}");
        return lines;
    }

    private void SkipWhenMacOSKeptNoCrashReport(string[] lines)
    {
        if (!OperatingSystem.IsMacOS() || !lines.Any(static line => line.Contains(WithoutSayingHow, StringComparison.Ordinal)))
        {
            return;
        }

        var isRefused = false;
        var isOfTheGame = false;
        foreach (var line in ReadMacOSCrashReporterLog())
        {
            if (line.Contains("Formulating", StringComparison.Ordinal))
            {
                isOfTheGame = line.Contains($"corpse[{_processId}]", StringComparison.Ordinal);
            }
            else if (isOfTheGame && line.Contains("Log limit exceeded", StringComparison.Ordinal))
            {
                isRefused = true;
            }
        }

        Assert.SkipWhen(
            isRefused,
            "macOS kept no report of this crash, and has none of an earlier crash like it to count it on, so nothing says how the game ended. " +
            "That's so after crash reports were deleted from ~/Library/Logs/DiagnosticReports: macOS goes on counting them. Restarting the Mac should end it.");
    }

    private static string[] ReadMacOSCrashReporterLog()
    {
        var startInfo = new ProcessStartInfo("/usr/bin/log")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        string[] arguments =
        [
            "show", "--last", "5m", "--style", "compact", "--predicate",
            "process == \"ReportCrash\" AND (eventMessage CONTAINS \"Formulating\" OR eventMessage CONTAINS \"Log limit exceeded\")"
        ];
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        process.ErrorDataReceived += static (_, _) => { };
        process.BeginErrorReadLine();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output.Split('\n');
    }

    private void AssertWatcherWroteNothing()
    {
        if (OperatingSystem.IsWindows())
        {
            Thread.Sleep(TimeSpan.FromSeconds(2));
        }

        var lines = ReadLines();
        Assert.DoesNotContain(lines, static line => line.Contains("The application crashed.", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, static line => line.Contains("without saying how.", StringComparison.Ordinal));
    }

    private string[] ReadLines()
    {
        var path = GetLogFilePath();
        if (path.Length == 0)
        {
            return [];
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n');
    }
}
