// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class EngineLoggerFactory(ImmutableArray<ILoggerProvider> providers) : ILoggerFactory
{
    public const LogLevel MinimumLevel = LogLevel.Information;

    public ILogger CreateLogger(string categoryName)
    {
        var loggers = ImmutableArray.CreateBuilder<ILogger>(providers.Length);
        foreach (var provider in providers)
        {
            loggers.Add(provider.CreateLogger(categoryName));
        }

        return new EngineLogger(loggers.MoveToImmutable());
    }

    public void AddProvider(ILoggerProvider provider)
    {
    }

    public void Dispose()
    {
    }

    private sealed class EngineLogger(ImmutableArray<ILogger> loggers) : ILogger
    {
        private static readonly Func<string, Exception?, string> MessageFormatter = static (message, _) => message;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            if (logLevel < MinimumLevel || logLevel == LogLevel.None)
            {
                return false;
            }

            foreach (var logger in loggers)
            {
                if (logger.IsEnabled(logLevel))
                {
                    return true;
                }
            }

            return false;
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
            foreach (var logger in loggers)
            {
                if (logger.IsEnabled(logLevel))
                {
                    logger.Log(logLevel, eventId, message, exception, MessageFormatter);
                }
            }
        }
    }
}
