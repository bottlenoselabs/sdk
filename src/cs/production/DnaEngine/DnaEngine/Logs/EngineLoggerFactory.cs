// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The loggers of an application that has no logger factory of its own. They give what's <see cref="LogLevel.Information" /> and more
///     severe, as Microsoft's logger factory does when it's not told otherwise, to the loggers of each provider: the log file's, if there's
///     one, and the <see cref="LogHistory" />'s.
/// </summary>
internal sealed class EngineLoggerFactory(ImmutableArray<ILoggerProvider> providers) : ILoggerFactory
{
    /// <summary>
    ///     The least severe of what's logged.
    /// </summary>
    public const LogLevel MinimumLevel = LogLevel.Information;

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        var loggers = ImmutableArray.CreateBuilder<ILogger>(providers.Length);
        foreach (var provider in providers)
        {
            loggers.Add(provider.CreateLogger(categoryName));
        }

        return new EngineLogger(loggers.MoveToImmutable());
    }

    /// <inheritdoc />
    public void AddProvider(ILoggerProvider provider)
    {
        // The application's, which has more than these, is given with ApplicationOptions.LoggerFactory instead
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // The application closes the log file
    }

    private sealed class EngineLogger(ImmutableArray<ILogger> loggers) : ILogger
    {
        // The message is made once, for all of them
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
