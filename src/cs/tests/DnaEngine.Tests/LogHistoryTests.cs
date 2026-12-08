// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using Microsoft.Extensions.Logging;

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     The newest messages that an application logged, which the developer menu's console shows.
/// </summary>
public sealed class LogHistoryTests
{
    [Fact]
    public void ItKeepsTheNewestMessages()
    {
        var history = new LogHistory();
        var messages = Enumerable.Range(0, LogHistory.Capacity + 10).Select(static i => i.ToString(CultureInfo.InvariantCulture)).ToArray();
        foreach (var message in messages)
        {
            history.Add(LogLevel.Information, "Game", message);
        }

        Assert.Equal(LogHistory.Capacity, history.Count);
        Assert.Equal(LogHistory.Capacity + 10, history.AddedCount);
        Assert.Equal("10", history[0].Message);
        Assert.Equal(messages[^1], history[history.Count - 1].Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => history[LogHistory.Capacity]);
    }

    [Fact]
    public void AMessagesNumberStaysTheSame()
    {
        var history = new LogHistory();
        history.Add(LogLevel.Warning, "Game", "First.");

        Assert.True(history.TryGet(0, out var first));
        Assert.Equal((LogLevel.Warning, "Game", "First."), (first.Level, first.Category, first.Message));
        Assert.False(history.TryGet(1, out _));
        for (var i = 0; i < LogHistory.Capacity; i++)
        {
            history.Add(LogLevel.Information, "Game", "Another.");
        }

        // Until it's too old to keep
        Assert.False(history.TryGet(0, out _));
        Assert.True(history.TryGet(1, out var second));
        Assert.Equal("Another.", second.Message);
        Assert.True(second.Time >= first.Time);
    }

    [Fact]
    public void AddingMakesNoGarbage()
    {
        // A message in a frame only costs its own string
        var history = new LogHistory();
        const string Message = "A message of a frame.";
        history.Add(LogLevel.Information, "Game", Message);

        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            history.Add(LogLevel.Information, "Game", Message);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - start);
    }
}
