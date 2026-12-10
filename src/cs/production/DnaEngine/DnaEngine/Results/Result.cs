// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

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

[PublicAPI]
public readonly record struct Result<T>
{
    private readonly T? _value;
    private readonly Error _error;
    private readonly bool _isSuccess;

    public Result(T value)
    {
        _value = value;
        _isSuccess = true;
    }

    public Result(Error error)
    {
        _error = error;
    }

    [MemberNotNullWhen(false, nameof(Value))]
    public bool IsError => !_isSuccess;

    public T? Value
    {
        get
        {
            if (Checks.IsEnabled && !_isSuccess)
            {
                Checks.Fail($"Result.Value is for a result that isn't an error, and this one is: {_error.Message}");
            }

            return _value;
        }
    }

    public Error Error => _error;

    public static implicit operator Result<T>(T value)
    {
        return new Result<T>(value);
    }

    public static implicit operator Result<T>(Error error)
    {
        return new Result<T>(error);
    }

    public Result ToResult()
    {
        return _isSuccess ? Result.Success : _error;
    }

    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        value = _value;
        return _isSuccess;
    }

    public override string ToString()
    {
        return _isSuccess ? _value?.ToString() ?? string.Empty : _error.Message;
    }
}
