// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine;

internal static partial class ChecksLogExtensions
{
    extension(Checks)
    {
        internal static ILogger Logger
        {
            get => FrameworkLog.ChecksLogger;
            set => FrameworkLog.ChecksLogger = value;
        }

        internal static void Fail(string message)
        {
            Checks.Fail(FrameworkLog.ChecksLogger, message);
        }

        internal static void Fail(
            ILogger logger,
            string message)
        {
            LogCheckFailed(logger, message);
            if (Debugger.IsAttached)
            {
                Debugger.Break();
            }
        }
    }

    [LoggerMessage(LogEventId.CheckFailed, LogLevel.Error, "{Message}")]
    private static partial void LogCheckFailed(ILogger logger, string message);
}
