// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Strings;

[PublicAPI]
public struct Name : IEquatable<Name>, ISpanFormattable, IUtf8SpanFormattable
{
    public const int MaximumLength = 31;

    private NameBytes _bytes;
    private byte _length;

    public Name(ReadOnlySpan<byte> utf8)
    {
        _ = Append(utf8);
    }

    public readonly int Capacity => MaximumLength;

    public readonly int Length => _length;

    public readonly bool IsEmpty => _length == 0;

    public static implicit operator Name(ReadOnlySpan<byte> utf8)
    {
        return new Name(utf8);
    }

    public static Name FromReadOnlySpan(ReadOnlySpan<byte> utf8)
    {
        return new Name(utf8);
    }

    public static bool operator ==(Name left, Name right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(Name left, Name right)
    {
        return !left.Equals(right);
    }

    [UnscopedRef]
    public readonly ReadOnlySpan<byte> AsUtf8()
    {
        return ((ReadOnlySpan<byte>)_bytes)[.._length];
    }

    public void Clear()
    {
        _length = 0;
    }

    public bool Append(ReadOnlySpan<byte> utf8)
    {
        var length = MemoryUtf8.Write(utf8, GetFree(), out var isWhole);
        return Advance(length, isWhole);
    }

    public bool Append<T>(T value, ReadOnlySpan<char> format = default)
        where T : IUtf8SpanFormattable
    {
        var length = MemoryUtf8.Write(value, format, GetFree(), out var isWhole);
        return Advance(length, isWhole);
    }

    public bool AppendFormat<T0>(
        ReadOnlySpan<byte> template,
        T0 value0)
        where T0 : IUtf8SpanFormattable
    {
        return AppendFormat(template, 1, value0, default(MemoryUtf8NoValue), default(MemoryUtf8NoValue), default(MemoryUtf8NoValue));
    }

    public bool AppendFormat<T0, T1>(
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1)
        where T0 : IUtf8SpanFormattable
        where T1 : IUtf8SpanFormattable
    {
        return AppendFormat(template, 2, value0, value1, default(MemoryUtf8NoValue), default(MemoryUtf8NoValue));
    }

    public bool AppendFormat<T0, T1, T2>(
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1,
        T2 value2)
        where T0 : IUtf8SpanFormattable
        where T1 : IUtf8SpanFormattable
        where T2 : IUtf8SpanFormattable
    {
        return AppendFormat(template, 3, value0, value1, value2, default(MemoryUtf8NoValue));
    }

    public bool AppendFormat<T0, T1, T2, T3>(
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
        return AppendFormat(template, 4, value0, value1, value2, value3);
    }


    public readonly bool Equals(Name other)
    {
        return AsUtf8().SequenceEqual(other.AsUtf8());
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is Name other && Equals(other);
    }

    public override readonly int GetHashCode()
    {
        return MemoryUtf8.GetHashCode(AsUtf8());
    }

    public override readonly string ToString()
    {
        return MemoryUtf8.ToString(AsUtf8());
    }

    public readonly string ToString(string? format, IFormatProvider? formatProvider)
    {
        return ToString();
    }

    public readonly bool TryFormat(
        Span<char> destination,
        out int charsWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        return MemoryUtf8.TryFormat(AsUtf8(), destination, out charsWritten);
    }

    public readonly bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        return MemoryUtf8.TryFormat(AsUtf8(), utf8Destination, out bytesWritten);
    }

    private bool AppendFormat<T0, T1, T2, T3>(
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
        var length = MemoryUtf8.Format(GetFree(), template, valueCount, value0, value1, value2, value3, out var isWhole);
        return Advance(length, isWhole);
    }

    [UnscopedRef]
    private Span<byte> GetFree()
    {
        return ((Span<byte>)_bytes)[_length..];
    }

    private bool Advance(int length, bool isWhole)
    {
        _length += (byte)length;
        if (!isWhole && Checks.IsEnabled)
        {
            Checks.Fail($"A Name has at most {MaximumLength} bytes of UTF-8, so the end of what was added to it, after '{this}', is left out.");
        }

        return isWhole;
    }
}
