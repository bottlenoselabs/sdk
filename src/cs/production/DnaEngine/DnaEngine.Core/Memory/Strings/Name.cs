// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.Memory.Strings;

[PublicAPI]
public struct Name : IEquatable<Name>, ISpanFormattable, IUtf8SpanFormattable
{
    public const int MaximumLength = 31;

    private NameBytes _bytes;
    private byte _length;

    public Name(ReadOnlySpan<char> text)
    {
        _ = Append(text);
    }

    public Name(ReadOnlySpan<byte> utf8)
    {
        _ = Append(utf8);
    }

    public readonly int Capacity => MaximumLength;

    public readonly int Length => _length;

    public readonly bool IsEmpty => _length == 0;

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

    public bool Append(ReadOnlySpan<char> text)
    {
        var length = MemoryUtf8.Write(text, GetFree(), out var isWhole);
        return Advance(length, isWhole);
    }

    public bool Append<T>(T value, ReadOnlySpan<char> format = default)
        where T : IUtf8SpanFormattable
    {
        var length = MemoryUtf8.Write(value, format, GetFree(), out var isWhole);
        return Advance(length, isWhole);
    }

    public bool Append(ref NameHandler text)
    {
        var isWhole = text.IsWhole;
        var length = MemoryUtf8.Write(text.AsUtf8(), GetFree(), out var isCopied);
        return Advance(length, isWhole && isCopied);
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
