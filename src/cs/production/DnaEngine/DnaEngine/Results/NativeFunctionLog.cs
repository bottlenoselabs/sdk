// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static partial class NativeFunctionLog
{
    [LoggerMessage(LogEventId.NativeFunctionFailed, LogLevel.Error, "Native function failed: '{FunctionName}'. Message: {ErrorMessage}")]
    public static partial void Failed(
        ILogger logger,
        string functionName,
        string errorMessage);
}
