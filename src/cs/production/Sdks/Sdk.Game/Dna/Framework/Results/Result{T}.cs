// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Results;

[PublicAPI]
public readonly struct Result<T> : IEquatable<Result<T>>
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
                Checks.Fail("Result.Value is for a result that isn't an error, and this one is: {0}"u8, _error);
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

    public static bool operator ==(in Result<T> left, in Result<T> right)
    {
        return left.IsEqualTo(in right);
    }

    public static bool operator !=(in Result<T> left, in Result<T> right)
    {
        return !left.IsEqualTo(in right);
    }

    public bool Equals(Result<T> other)
    {
        return IsEqualTo(in other);
    }

    public override bool Equals(object? obj)
    {
        return obj is Result<T> other && IsEqualTo(in other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_isSuccess, _value, _error);
    }

    private bool IsEqualTo(in Result<T> other)
    {
        return _isSuccess == other._isSuccess
            && _error == other._error
            && EqualityComparer<T>.Default.Equals(_value, other._value);
    }
}
