// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Tests;

public sealed class CrashEvidenceTests
{
    private const string MacOSCrashReport = """
        {"app_name":"Game","timestamp":"2026-12-11 18:01:53.00 -0500","bug_type":"309","name":"Game"}
        {
          "coalitionID" : 106922,
          "pid" : 34717,
          "procName" : "Game",
          "parentPid" : 34714,
          "responsiblePid" : 11911,
          "exception" : {"codes":"0x0000000000000001, 0x0000000000000008","rawCodes":[1,8],"type":"EXC_BAD_ACCESS","signal":"SIGSEGV","subtype":"KERN_INVALID_ADDRESS at 0x0000000000000008"},
          "termination" : {"flags":0,"code":11,"namespace":"SIGNAL","indicator":"Segmentation fault: 11","byProc":"exc handler","byPid":34717},
          "threads" : []
        }
        """;

    [Theory]
    [InlineData(0xC0000005u, "An access violation (0xC0000005).")]
    [InlineData(0xC00000FDu, "A stack overflow (0xC00000FD).")]
    [InlineData(0xC0000409u, "A fail fast, or a stack buffer overrun (0xC0000409).")]
    [InlineData(0xE0434352u, "A .NET exception (0xE0434352).")]
    [InlineData(0x80131623u, "A fail fast of .NET (0x80131623).")]
    [InlineData(0x80000003u, "A breakpoint (0x80000003).")]
    [InlineData(0xC0000142u, "An exception (0xC0000142).")]
    public void AWindowsExitCodeOfAnExceptionSaysWhichOne(uint exitCode, string crash)
    {
        Assert.Equal(crash, CrashEvidence.DescribeWindowsExitCode(exitCode));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(70u)]
    [InlineData(0xFFFFFFFFu)]
    [InlineData(0xC000013Au)]
    public void OtherWindowsExitCodesAreNoCrash(uint exitCode)
    {
        Assert.Null(CrashEvidence.DescribeWindowsExitCode(exitCode));
    }

    [Fact]
    public void AMacOSCrashReportSaysHowTheProcessEnded()
    {
        Assert.Equal("Segmentation fault: 11 (EXC_BAD_ACCESS, SIGSEGV).", CrashEvidence.DescribeMacOSCrashReport(MacOSCrashReport, 34717));
    }

    [Theory]
    [InlineData(34714)]
    [InlineData(11911)]
    [InlineData(1)]
    public void AMacOSCrashReportOfAnotherProcessIsNotUsed(int processId)
    {
        Assert.Null(CrashEvidence.DescribeMacOSCrashReport(MacOSCrashReport, processId));
    }

    [Fact]
    public void AMacOSCrashReportOfAnApplicationSaysHowItsProcessEnded()
    {
        Assert.Equal("Segmentation fault: 11 (EXC_BAD_ACCESS, SIGSEGV).", CrashEvidence.DescribeMacOSCrashReport(MacOSCrashReport, "Game"));
    }

    [Theory]
    [InlineData("Gam")]
    [InlineData("Game2")]
    [InlineData("game")]
    [InlineData("dotnet")]
    public void AMacOSCrashReportOfAnotherApplicationIsNotUsed(string processName)
    {
        Assert.Null(CrashEvidence.DescribeMacOSCrashReport(MacOSCrashReport, processName));
    }

    [Fact]
    public void AMacOSCrashReportWithoutHowItEndedStillSaysItCrashed()
    {
        Assert.Equal("It crashed.", CrashEvidence.DescribeMacOSCrashReport("{\n  \"pid\" : 7,\n}", 7));
    }

    [Theory]
    [InlineData("Stack overflow.|Repeated 100 times:|   at Game.Recurse()", "Stack overflow.")]
    [InlineData("Process terminated.|The game fails fast.|   at Game.Fail()", "Process terminated. The game fails fast.")]
    [InlineData("Process terminated. The game fails fast.", "Process terminated. The game fails fast.")]
    [InlineData("Loading.|Unhandled exception. System.InvalidOperationException: Why.", "Unhandled exception. System.InvalidOperationException: Why.")]
    public void TheMessageOfDotNetSaysHowTheProcessEnded(string lines, string crash)
    {
        Assert.Equal(crash, CrashEvidence.FindDotNetMessage(lines.Split('|')));
    }

    [Fact]
    public void OtherLinesHaveNoMessageOfDotNet()
    {
        Assert.Null(CrashEvidence.FindDotNetMessage(["Loading.", "The level has no exit."]));
    }
}
