// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Unicode;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[DontFragment]
public readonly struct Name : IEquatable<Name>, ISpanFormattable, IUtf8SpanFormattable
{
    public const int MaximumLength = 31;

    private readonly NameBytes _bytes;
    private readonly byte _length;

    public Name(ReadOnlySpan<char> text)
    {
        Span<byte> bytes = stackalloc byte[MaximumLength];
        var status = Utf8.FromUtf16(text, bytes, out var charsRead, out var length);
        if (status == OperationStatus.DestinationTooSmall && Checks.IsEnabled)
        {
            Checks.Fail($"A Name has at most {MaximumLength} bytes of UTF-8, and '{text}' has {Encoding.UTF8.GetByteCount(text)}, so it keeps the first {charsRead} characters.");
        }

        bytes[..length].CopyTo(_bytes);
        _length = (byte)length;
    }

    public Name(ReadOnlySpan<byte> utf8)
    {
        var length = Math.Min(utf8.Length, MaximumLength);
        while (length > 0 && length < utf8.Length && (utf8[length] & 0xC0) == 0x80)
        {
            length--;
        }

        if (length < utf8.Length && Checks.IsEnabled)
        {
            Checks.Fail($"A Name has at most {MaximumLength} bytes of UTF-8, and one with {utf8.Length} keeps the first {length}.");
        }

        utf8[..length].CopyTo(_bytes);
        _length = (byte)length;
    }

    public int Length => _length;

    public bool IsEmpty => _length == 0;

    public static bool operator ==(Name left, Name right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(Name left, Name right)
    {
        return !left.Equals(right);
    }

    [UnscopedRef]
    public ReadOnlySpan<byte> AsUtf8()
    {
        return ((ReadOnlySpan<byte>)_bytes)[.._length];
    }

    public bool Equals(Name other)
    {
        return AsUtf8().SequenceEqual(other.AsUtf8());
    }

    public override bool Equals(object? obj)
    {
        return obj is Name other && Equals(other);
    }

    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.AddBytes(AsUtf8());
        return hash.ToHashCode();
    }

    public override string ToString()
    {
        return Encoding.UTF8.GetString(AsUtf8());
    }

    public string ToString(string? format, IFormatProvider? formatProvider)
    {
        return ToString();
    }

    public bool TryFormat(
        Span<char> destination,
        out int charsWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        return Encoding.UTF8.TryGetChars(AsUtf8(), destination, out charsWritten);
    }

    public bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        var bytes = AsUtf8();
        if (!bytes.TryCopyTo(utf8Destination))
        {
            bytesWritten = 0;
            return false;
        }

        bytesWritten = bytes.Length;
        return true;
    }

    [InlineArray(MaximumLength)]
    private struct NameBytes
    {
        private byte _element;
    }
}
