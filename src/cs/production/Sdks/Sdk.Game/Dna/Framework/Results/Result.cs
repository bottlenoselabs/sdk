// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Results;

[PublicAPI]
public readonly struct Result : IEquatable<Result>, IUtf8SpanFormattable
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

    public bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        return IsError
            ? _error.TryFormat(utf8Destination, out bytesWritten, format, provider)
            : MemoryUtf8.TryFormat("Success"u8, utf8Destination, out bytesWritten);
    }

    public static bool operator ==(in Result left, in Result right)
    {
        return left.IsEqualTo(in right);
    }

    public static bool operator !=(in Result left, in Result right)
    {
        return !left.IsEqualTo(in right);
    }

    public bool Equals(Result other)
    {
        return IsEqualTo(in other);
    }

    public override bool Equals(object? obj)
    {
        return obj is Result other && IsEqualTo(in other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(IsError, _error);
    }

    private bool IsEqualTo(in Result other)
    {
        return IsError == other.IsError
            && _error == other._error;
    }
}
