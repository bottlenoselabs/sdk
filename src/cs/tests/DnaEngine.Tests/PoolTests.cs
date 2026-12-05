// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     Logging what was leased from a pool and never came back.
/// </summary>
public sealed class PoolTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void LogsLeaksWhenTracked(bool isEnabled, bool isLogged)
    {
        var logger = new ListLogger();
        using var pool = new Pool<Item>(logger, () => new Item(), "Items", isEnabledTrackLeaks: isEnabled);
        Leak(pool);
        GC.Collect();
        GC.WaitForPendingFinalizers();

        var warnings = logger.Warnings.ToArray();
        Assert.Equal(isLogged ? 1 : 0, warnings.Length);
        Assert.All(warnings, warning => Assert.Contains(nameof(Leak), warning, StringComparison.Ordinal));
    }

    [Fact]
    public void DoesntTrackLeaksByDefault()
    {
        // Tracking makes garbage with each lease, so games don't have it unless they ask
        var logger = new ListLogger();
        using var pool = new Pool<Item>(logger, () => new Item(), "Items");
        Leak(pool);
        GC.Collect();
        GC.WaitForPendingFinalizers();

        Assert.Empty(logger.Warnings);
    }

    // Not inlined, so that nothing keeps the item from the garbage collector
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Leak(Pool<Item> pool)
    {
        Assert.NotNull(pool.GetOrCreate());
    }

    private sealed class Item : Poolable<Item>
    {
        protected override void Reset()
        {
        }
    }

    private sealed class ListLogger : ILogger
    {
        public ConcurrentQueue<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel >= LogLevel.Warning;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Warnings.Enqueue(formatter(state, exception));
        }
    }
}
