// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly partial record struct Error
{
    private readonly string? _message;

    public Error(ErrorCode code, string message)
    {
        Code = code;
        _message = message;
    }

    public ErrorCode Code { get; }

    public string Message => _message ?? string.Empty;

    public override string ToString()
    {
        return Message;
    }
}
