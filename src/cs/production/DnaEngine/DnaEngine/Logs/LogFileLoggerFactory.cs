// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     <see cref="LogFile.LoggerFactory" />: loggers that only write to a <see cref="LogFile" />.
/// </summary>
internal sealed class LogFileLoggerFactory(LogFile file) : ILoggerFactory
{
    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        return new LogFileLogger(file, categoryName, LogLevel.Information);
    }

    /// <inheritdoc />
    public void AddProvider(ILoggerProvider provider)
    {
        // The application's, which has more than the file, is given with ApplicationOptions.LoggerFactory instead
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // The file closes itself
    }
}
