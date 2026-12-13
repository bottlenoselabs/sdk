// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Results;

[PublicAPI]
public readonly unsafe struct Error : IEquatable<Error>, IUtf8SpanFormattable
{
    private readonly ErrorThreadTexts* _texts;
    private readonly long _sequence;

    public Error(ErrorCode code, ReadOnlySpan<byte> message)
    {
        Code = code;
        _texts = ErrorTexts.BeginWrite(out _sequence, out var destination);
        var length = MemoryUtf8.Write(message, destination, out _);
        ErrorTexts.EndWrite(_texts, _sequence, length);
    }

    internal Error(ErrorCode code, string message)
    {
        Code = code;
        _texts = ErrorTexts.BeginWrite(out _sequence, out var destination);
        var length = MemoryUtf8.Write(message.AsSpan(), destination, out _);
        ErrorTexts.EndWrite(_texts, _sequence, length);
    }

    private Error(
        ErrorCode code,
        ErrorThreadTexts* texts,
        long sequence)
    {
        Code = code;
        _texts = texts;
        _sequence = sequence;
    }

    public ErrorCode Code { get; }

    public string Message
    {
        get
        {
            Span<byte> text = stackalloc byte[ErrorTextBytes.Length];
            _ = TryFormat(text, out var length, default, null);
            return Encoding.UTF8.GetString(text[..length]);
        }
    }

    public static bool operator ==(Error left, Error right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(Error left, Error right)
    {
        return !left.Equals(right);
    }

    public static Error Create<T0>(
        ErrorCode code,
        ReadOnlySpan<byte> template,
        T0 value0)
        where T0 : IUtf8SpanFormattable
    {
        return Create(code, template, 1, value0, default(MemoryUtf8NoValue), default(MemoryUtf8NoValue), default(MemoryUtf8NoValue));
    }

    public static Error Create<T0, T1>(
        ErrorCode code,
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1)
        where T0 : IUtf8SpanFormattable
        where T1 : IUtf8SpanFormattable
    {
        return Create(code, template, 2, value0, value1, default(MemoryUtf8NoValue), default(MemoryUtf8NoValue));
    }

    public static Error Create<T0, T1, T2>(
        ErrorCode code,
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1,
        T2 value2)
        where T0 : IUtf8SpanFormattable
        where T1 : IUtf8SpanFormattable
        where T2 : IUtf8SpanFormattable
    {
        return Create(code, template, 3, value0, value1, value2, default(MemoryUtf8NoValue));
    }

    public static Error Create<T0, T1, T2, T3>(
        ErrorCode code,
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1,
        T2 value2,
        T3 value3)
        where T0 : IUtf8SpanFormattable
        where T1 : IUtf8SpanFormattable
        where T2 : IUtf8SpanFormattable
        where T3 : IUtf8SpanFormattable
    {
        return Create(code, template, 4, value0, value1, value2, value3);
    }

    public bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        if (ErrorTexts.TryRead(_texts, _sequence, utf8Destination, out bytesWritten))
        {
            return true;
        }

        var name = ErrorTexts.GetName(Code);
        bytesWritten = name.TryCopyTo(utf8Destination) ? name.Length : 0;
        return bytesWritten == name.Length;
    }

    public bool Equals(Error other)
    {
        return Code == other.Code && _texts == other._texts && _sequence == other._sequence;
    }

    public override bool Equals(object? obj)
    {
        return obj is Error other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Code, (nint)_texts, _sequence);
    }

    public override string ToString()
    {
        return Message;
    }

    private static Error Create<T0, T1, T2, T3>(
        ErrorCode code,
        ReadOnlySpan<byte> template,
        int valueCount,
        T0 value0,
        T1 value1,
        T2 value2,
        T3 value3)
        where T0 : IUtf8SpanFormattable
        where T1 : IUtf8SpanFormattable
        where T2 : IUtf8SpanFormattable
        where T3 : IUtf8SpanFormattable
    {
        var texts = ErrorTexts.BeginWrite(out var sequence, out var destination);
        var length = MemoryUtf8.Format(destination, template, valueCount, value0, value1, value2, value3, out _);
        ErrorTexts.EndWrite(texts, sequence, length);
        return new Error(code, texts, sequence);
    }
}
