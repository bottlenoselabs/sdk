// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class LogHistoryProvider(LogHistory history) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName)
    {
        return new LogHistoryLogger(history, categoryName);
    }

    public void Dispose()
    {
    }

    private sealed class LogHistoryLogger(LogHistory history, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel != LogLevel.None;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            var message = formatter(state, exception);
            history.Add(logLevel, category, exception == null ? message : $"{message} {exception.GetType().Name}: {exception.Message}");
        }
    }
}
