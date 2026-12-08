// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     A logger factory that keeps the providers that are added to it, and the messages of its loggers, for an application to log to.
/// </summary>
internal sealed class ListLoggerFactory : ILoggerFactory, ILogger
{
    public List<ILoggerProvider> Providers { get; } = [];

    public ConcurrentQueue<string> Messages { get; } = [];

    public ILogger CreateLogger(string categoryName)
    {
        return this;
    }

    public void AddProvider(ILoggerProvider provider)
    {
        Providers.Add(provider);
    }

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
        Messages.Enqueue(formatter(state, exception));
    }

    public void Dispose()
    {
    }
}
