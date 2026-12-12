// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine;

internal static class ErrorNativeExtensions
{
    private static ILogger _loggerNativeFunction = NullLogger.Instance;

    extension(Error)
    {
        internal static ILogger LoggerNativeFunction
        {
            get => _loggerNativeFunction;
            set => _loggerNativeFunction = value;
        }

        internal static string GetNativeMessage()
        {
            return CString.ToString(SDL_GetError());
        }

        internal static Error NativeFunctionFailed(string functionName)
        {
            var message = Error.GetNativeMessage();
            NativeFunctionLog.Failed(_loggerNativeFunction, functionName, message);
            return new Error(ErrorCode.NativeFunctionFailed, $"{functionName} failed: {message}");
        }
    }
}
