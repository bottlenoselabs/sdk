// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class MacOSCrashReportSearchTests : IDisposable
{
    private const int ProcessId = 34717;

    private static readonly DateTime StartTime = DateTime.UtcNow - TimeSpan.FromMinutes(10);
    private static readonly DateTime EndTime = DateTime.UtcNow - TimeSpan.FromSeconds(1);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"dnaengine-crash-reports-{Guid.NewGuid():N}");

    public MacOSCrashReportSearchTests()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has these crash reports, and a file's creation time to tell an earlier one by");
        _ = Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void TheReportOfTheProcessIsFound()
    {
        var path = WriteReport("Game-1.ips", ProcessId, "Game", "SIGSEGV");
        _ = WriteReport("Game-2.ips", ProcessId + 1, "Game", "SIGABRT");

        var report = Search().Find();

        Assert.NotNull(report);
        Assert.Equal(path, report.Path);
        Assert.Equal("It crashed (EXC_CRASH, SIGSEGV).", report.Crash);
        Assert.False(report.IsOfEarlierCrash);
    }

    [Fact]
    public void AReportOfAnotherProcessIsNotFound()
    {
        _ = WriteReport("Game-1.ips", ProcessId + 1, "Game", "SIGSEGV");

        Assert.Null(Search().Find());
    }

    [Fact]
    public void AnEarlierReportThatMacOSCountedTheCrashOnIsFound()
    {
        var path = WriteEarlierReport("Game-1.ips", "Game", "SIGSEGV", countedAt: DateTime.UtcNow);
        _ = WriteEarlierReport("Game-2.ips", "Game", "SIGABRT", countedAt: null);

        var report = Search().Find();

        Assert.NotNull(report);
        Assert.Equal(path, report.Path);
        Assert.Equal("It crashed (EXC_CRASH, SIGSEGV).", report.Crash);
        Assert.True(report.IsOfEarlierCrash);
    }

    [Fact]
    public void AnEarlierReportOfAnotherApplicationIsNotFound()
    {
        _ = WriteEarlierReport("Other-1.ips", "Other", "SIGSEGV", countedAt: DateTime.UtcNow);

        Assert.Null(Search().Find());
    }

    [Fact]
    public void AnEarlierReportThatWasCountedOnBeforeTheGameEndedIsNotFound()
    {
        _ = WriteEarlierReport("Game-1.ips", "Game", "SIGSEGV", countedAt: EndTime - TimeSpan.FromMinutes(1));

        Assert.Null(Search().Find());
    }

    [Fact]
    public void TwoEarlierReportsDoNotSayWhichCrashItWas()
    {
        _ = WriteEarlierReport("Game-1.ips", "Game", "SIGSEGV", countedAt: DateTime.UtcNow);
        _ = WriteEarlierReport("Game-2.ips", "Game", "SIGABRT", countedAt: DateTime.UtcNow);

        Assert.Null(Search().Find());
    }

    [Fact]
    public void TheReportOfTheProcessIsFoundBeforeAnEarlierOne()
    {
        _ = WriteEarlierReport("Game-1.ips", "Game", "SIGSEGV", countedAt: DateTime.UtcNow);
        var path = WriteReport("Game-2.ips", ProcessId, "Game", "SIGABRT");

        var report = Search().Find();

        Assert.NotNull(report);
        Assert.Equal(path, report.Path);
        Assert.False(report.IsOfEarlierCrash);
    }

    [Fact]
    public void AnEarlierReportWaitsForAReportThatIsBeingWritten()
    {
        _ = WriteEarlierReport("Game-1.ips", "Game", "SIGSEGV", countedAt: DateTime.UtcNow);
        _ = WriteReport(".Game-2.ips", ProcessId, "Game", "SIGABRT");

        Assert.Null(Search().Find());
    }

    [Fact]
    public void AReportThatAnotherApplicationWritesDoesNotHoldUpAnEarlierOne()
    {
        var path = WriteEarlierReport("Game-1.ips", "Game", "SIGSEGV", countedAt: DateTime.UtcNow);
        _ = WriteReport(".GameServer-2.ips", ProcessId + 1, "GameServer", "SIGABRT");

        var report = Search().Find();

        Assert.NotNull(report);
        Assert.Equal(path, report.Path);
        Assert.True(report.IsOfEarlierCrash);
    }

    private MacOSCrashReportSearch Search()
    {
        return new MacOSCrashReportSearch
        {
            ReportsDirectory = _directory,
            ProcessId = ProcessId,
            ProcessName = "Game",
            StartTime = StartTime,
            EndTime = EndTime,
            SearchTime = TimeSpan.FromMilliseconds(400),
            PollTime = TimeSpan.FromMilliseconds(10),
            EarlierCrashTime = TimeSpan.FromMilliseconds(50)
        };
    }

    private string WriteReport(
        string name,
        int processId,
        string processName,
        string signal)
    {
        var path = Path.Combine(_directory, name);
        var text = string.Create(
            CultureInfo.InvariantCulture,
            $$"""
              {"app_name":"{{processName}}","bug_type":"309","name":"{{processName}}"}
              {
                "pid" : {{processId}},
                "procName" : "{{processName}}",
                "exception" : {"type":"EXC_CRASH","signal":"{{signal}}"},
                "threads" : []
              }
              """);
        File.WriteAllText(path, text);
        return path;
    }

    private string WriteEarlierReport(
        string name,
        string processName,
        string signal,
        DateTime? countedAt)
    {
        var path = WriteReport(name, ProcessId - 100, processName, signal);
        var creationTime = StartTime - TimeSpan.FromHours(1);
        File.SetCreationTimeUtc(path, creationTime);
        File.SetLastWriteTimeUtc(path, countedAt ?? creationTime);
        Assert.Equal(creationTime, File.GetCreationTimeUtc(path), TimeSpan.FromSeconds(1));
        return path;
    }
}
