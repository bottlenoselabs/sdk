// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1032

[PublicAPI]
public sealed class NativeFunctionFailedException : Exception
{
    public string FunctionName { get; }

    public NativeFunctionFailedException(string functionName, string message)
        : base(message)
    {
        FunctionName = functionName;
    }
}
