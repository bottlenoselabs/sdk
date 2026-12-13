// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine;

internal static unsafe class FrameworkLog
{
    private static ILogger _logger = NullLogger.Instance;
    private static ILogger _checksLogger = NullLogger.Instance;

    public static ILogger Logger
    {
        get => _logger;
        set
        {
            _logger = value;
            Log.Writer = &Write;
        }
    }

    public static ILogger ChecksLogger
    {
        get => _checksLogger;
        set
        {
            _checksLogger = value;
            Log.Writer = &Write;
        }
    }

    private static void Write(
        LogLevel level,
        int eventId,
        ReadOnlySpan<byte> message)
    {
        var logger = eventId == LogEventId.CheckFailed ? _checksLogger : _logger;
        if (logger.IsEnabled(level))
        {
            logger.Log(level, new EventId(eventId), Encoding.UTF8.GetString(message), null, static (text, _) => text);
        }
    }
}
