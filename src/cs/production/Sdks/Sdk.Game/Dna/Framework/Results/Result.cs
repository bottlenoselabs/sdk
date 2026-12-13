// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Results;

[PublicAPI]
public readonly record struct Result
{
    private readonly Error _error;

    private Result(Error error)
    {
        _error = error;
        IsError = true;
    }

    public static Result Success => default;

    public bool IsError { get; }

    public Error Error => _error;

    public static implicit operator Result(Error error)
    {
        return new Result(error);
    }

    public static Result FromError(Error error)
    {
        return new Result(error);
    }

    public override string ToString()
    {
        return IsError ? _error.Message : "Success";
    }
}
