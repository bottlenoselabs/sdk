// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine;

public readonly partial record struct Error
{
    internal static ILogger LoggerNativeFunction { get; set; } = NullLogger.Instance;

    internal static string GetNativeMessage()
    {
        return CString.ToString(SDL_GetError());
    }

    internal static Error NativeFunctionFailed(string functionName)
    {
        var message = GetNativeMessage();
        NativeFunctionLog.Failed(LoggerNativeFunction, functionName, message);
        return new Error(ErrorCode.NativeFunctionFailed, $"{functionName} failed: {message}");
    }
}

internal static partial class NativeFunctionLog
{
    [LoggerMessage(LogEventId.NativeFunctionFailed, LogLevel.Error, "Native function failed: '{FunctionName}'. Message: {ErrorMessage}")]
    public static partial void Failed(
        ILogger logger,
        string functionName,
        string errorMessage);
}
