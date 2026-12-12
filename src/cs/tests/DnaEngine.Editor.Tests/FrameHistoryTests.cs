// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine.Editor.Tests;

public sealed class FrameHistoryTests
{
    private const long Start = 1_000;

    [Fact]
    public void AFrameLastsFromOneBeginToTheNext()
    {
        var history = new FrameHistory();

        history.BeginFrame(Start, TimeSpan.Zero);
        history.BeginFrame(Start + Milliseconds(10), TimeSpan.Zero);
        history.BeginFrame(Start + Milliseconds(40), TimeSpan.Zero);

        Assert.Equal(20, history.Average, 0.01f);
        Assert.Equal(30, history.Slowest, 0.01f);
        Assert.Equal(2, history.FirstIndex);
    }

    [Fact]
    public void TheTimeWithoutWaitingLeavesOutTheWaitForTheScreen()
    {
        var history = new FrameHistory();

        history.BeginFrame(Start, TimeSpan.Zero);
        history.BeginFrame(Start + Milliseconds(16), TimeSpan.FromMilliseconds(12));
        history.BeginFrame(Start + Milliseconds(32), TimeSpan.FromMilliseconds(20));

        Assert.Equal(16, history.Average, 0.01f);
        Assert.Equal(2, history.AverageWithoutWait, 0.01f);
    }

    [Fact]
    public void TheTimeThatItWasPausedIsntAFrame()
    {
        var history = new FrameHistory();
        history.BeginFrame(Start, TimeSpan.Zero);
        history.BeginFrame(Start + Milliseconds(10), TimeSpan.Zero);

        history.Pause();
        history.BeginFrame(Start + Milliseconds(5_000), TimeSpan.Zero);
        history.BeginFrame(Start + Milliseconds(5_010), TimeSpan.Zero);

        Assert.Equal(10, history.Average, 0.01f);
        Assert.Equal(10, history.Slowest, 0.01f);
    }

    [Fact]
    public void OnlyTheLastFramesAreKept()
    {
        var history = new FrameHistory();
        var timestamp = Start;
        history.BeginFrame(timestamp, TimeSpan.Zero);
        timestamp += Milliseconds(500);
        history.BeginFrame(timestamp, TimeSpan.Zero);

        for (var i = 0; i < FrameHistory.Capacity; i++)
        {
            timestamp += Milliseconds(8);
            history.BeginFrame(timestamp, TimeSpan.Zero);
        }

        Assert.Equal(8, history.Slowest, 0.01f);
        Assert.Equal(8, history.Average, 0.01f);
    }

    [Fact]
    public void ClearForgetsTheFrames()
    {
        var history = new FrameHistory();
        history.BeginFrame(Start, TimeSpan.Zero);
        history.BeginFrame(Start + Milliseconds(10), TimeSpan.Zero);

        history.Clear();

        Assert.Equal(0, history.Average);
        Assert.Equal(0, history.Slowest);
    }

    private static long Milliseconds(int count)
    {
        return count * Stopwatch.Frequency / 1000;
    }
}
