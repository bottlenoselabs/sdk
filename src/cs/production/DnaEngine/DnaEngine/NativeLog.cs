// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Sends SDL's own log messages to <see cref="ILogger" />, one logger per SDL log category: <c>SDL.Video</c>,
///     <c>SDL.Input</c>, and so on.
/// </summary>
internal static unsafe partial class NativeLog
{
    // In the order of SDL_LogCategory
    private static readonly string[] CategoryNames =
        ["Application", "Error", "Assert", "System", "Audio", "Video", "Render", "Input", "Test", "Gpu"];

    // Created up front: SDL calls OnLog from any thread
    private static ILogger[] _loggersByCategory = [];
    private static ILogger _loggerOtherCategories = NullLogger.Instance;

    /// <summary>
    ///     Sends SDL's messages to loggers from <paramref name="loggerFactory" />, and sets which ones SDL produces at all. The
    ///     <c>SDL_LOGGING</c> environment variable, SDL's own setting, wins over <paramref name="minimumLevel" />.
    /// </summary>
    public static void Initialize(ILoggerFactory loggerFactory, LogLevel minimumLevel)
    {
        var loggersByCategory = new ILogger[CategoryNames.Length];
        for (var i = 0; i < CategoryNames.Length; i++)
        {
            loggersByCategory[i] = loggerFactory.CreateLogger("SDL." + CategoryNames[i]);
        }

        _loggersByCategory = loggersByCategory;
        _loggerOtherCategories = loggerFactory.CreateLogger("SDL");
        SDL_SetLogOutputFunction(new SDL_LogOutputFunction { Pointer = &OnLog }, null);

        // SDL_SetLogPriorities would override SDL_LOGGING, so only set priorities when it's not
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SDL_LOGGING")))
        {
            SDL_SetLogPriorities(ToPriority(minimumLevel));
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnLog(
        void* userData,
        int category,
        SDL_LogPriority priority,
        CString message)
    {
        var loggers = _loggersByCategory;
        var logger = category >= 0 && category < loggers.Length ? loggers[category] : _loggerOtherCategories;
        var level = ToLogLevel(priority);
        if (logger.IsEnabled(level))
        {
#pragma warning disable CA1873 // Only converted to a string when enabled: the IsEnabled check above, with a level that isn't a constant
            LogMessage(logger, level, CString.ToString(message));
#pragma warning restore CA1873
        }
    }

    private static LogLevel ToLogLevel(SDL_LogPriority priority)
    {
        return priority switch
        {
            SDL_LogPriority.SDL_LOG_PRIORITY_TRACE or SDL_LogPriority.SDL_LOG_PRIORITY_VERBOSE => LogLevel.Trace,
            SDL_LogPriority.SDL_LOG_PRIORITY_DEBUG => LogLevel.Debug,
            SDL_LogPriority.SDL_LOG_PRIORITY_INFO => LogLevel.Information,
            SDL_LogPriority.SDL_LOG_PRIORITY_WARN => LogLevel.Warning,
            SDL_LogPriority.SDL_LOG_PRIORITY_ERROR => LogLevel.Error,
            _ => LogLevel.Critical
        };
    }

    private static SDL_LogPriority ToPriority(LogLevel level)
    {
        return level switch
        {
            LogLevel.Trace => SDL_LogPriority.SDL_LOG_PRIORITY_TRACE,
            LogLevel.Debug => SDL_LogPriority.SDL_LOG_PRIORITY_DEBUG,
            LogLevel.Information => SDL_LogPriority.SDL_LOG_PRIORITY_INFO,
            LogLevel.Warning => SDL_LogPriority.SDL_LOG_PRIORITY_WARN,
            LogLevel.Error => SDL_LogPriority.SDL_LOG_PRIORITY_ERROR,
            LogLevel.Critical => SDL_LogPriority.SDL_LOG_PRIORITY_CRITICAL,
            _ => SDL_LogPriority.SDL_LOG_PRIORITY_COUNT // None: above every priority, so SDL logs nothing
        };
    }

    [LoggerMessage(EventId = LogEventId.NativeLog, Message = "{Message}", SkipEnabledCheck = true)]
    private static partial void LogMessage(
        ILogger logger,
        LogLevel level,
        string message);
}
