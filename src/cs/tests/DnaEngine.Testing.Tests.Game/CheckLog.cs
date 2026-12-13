// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Dna.Framework.Logs;
using Microsoft.Extensions.Logging;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal sealed class CheckLog : ILogger
{
    public int FailedCount { get; private set; }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (eventId.Id == LogEventId.CheckFailed)
        {
            FailedCount++;
        }
    }
}
