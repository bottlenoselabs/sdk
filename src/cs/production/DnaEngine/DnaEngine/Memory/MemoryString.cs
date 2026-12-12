// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Unicode;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly unsafe struct MemoryString : IEquatable<MemoryString>, ISpanFormattable, IUtf8SpanFormattable, IDisposable
{
    private readonly MemoryAllocator _allocator;
    private readonly MemoryBlock _block;

    private MemoryString(MemoryAllocator allocator, MemoryBlock block)
    {
        _allocator = allocator;
        _block = block;
    }

    public int Capacity => _block.IsEmpty ? 0 : _block.Length - sizeof(int);

    public int Length => _block.IsEmpty ? 0 : *LengthAddress;

    public bool IsEmpty => Length == 0;

    public bool IsAlive => !_block.IsEmpty && _allocator.IsAlive;

    private int* LengthAddress => (int*)_block.Address;

    private byte* Bytes => _block.Address + sizeof(int);

    public static bool operator ==(MemoryString left, MemoryString right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryString left, MemoryString right)
    {
        return !left.Equals(right);
    }

    public static MemoryString Create(
        MemoryAllocator allocator,
        int capacity,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        if (capacity < 0 || capacity > int.MaxValue - sizeof(int))
        {
            Checks.Fail($"A MemoryString was asked for a capacity of {capacity} bytes at {callerFile}:{callerLine}.");
            return default;
        }

        var block = allocator.Allocate(capacity + sizeof(int), sizeof(int), callerFile, callerLine);
        return block.IsEmpty ? default : new MemoryString(allocator, block);
    }

    public ReadOnlySpan<byte> AsUtf8()
    {
        return _block.IsEmpty ? default : new ReadOnlySpan<byte>(Bytes, *LengthAddress);
    }

    public void Clear()
    {
        if (!_block.IsEmpty)
        {
            *LengthAddress = 0;
        }
    }

    public bool Append(ReadOnlySpan<byte> utf8)
    {
        var free = GetFree();
        var length = Math.Min(utf8.Length, free.Length);
        while (length > 0 && length < utf8.Length && (utf8[length] & 0xC0) == 0x80)
        {
            length--;
        }

        utf8[..length].CopyTo(free);
        return Advance(length, length == utf8.Length);
    }

    public bool Append(ReadOnlySpan<char> text)
    {
        var status = Utf8.FromUtf16(text, GetFree(), out _, out var length);
        return Advance(length, status == OperationStatus.Done);
    }

    public bool Append<T>(T value, ReadOnlySpan<char> format = default)
        where T : IUtf8SpanFormattable
    {
        var isWritten = value.TryFormat(GetFree(), out var length, format, CultureInfo.InvariantCulture);
        return Advance(isWritten ? length : 0, isWritten);
    }

    public bool Append([InterpolatedStringHandlerArgument("")] ref MemoryStringHandler text)
    {
        return text.IsWhole;
    }

    public bool Equals(MemoryString other)
    {
        return AsUtf8().SequenceEqual(other.AsUtf8());
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryString other && Equals(other);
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
        return Utf8.ToUtf16(AsUtf8(), destination, out _, out charsWritten) == OperationStatus.Done;
    }

    public bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        var text = AsUtf8();
        bytesWritten = text.TryCopyTo(utf8Destination) ? text.Length : 0;
        return bytesWritten == text.Length;
    }

    public void Dispose()
    {
        if (IsAlive)
        {
            _allocator.Free(_block);
        }
    }

    private Span<byte> GetFree()
    {
        return _block.IsEmpty ? default : new Span<byte>(Bytes + *LengthAddress, Capacity - *LengthAddress);
    }

    private bool Advance(int length, bool isWhole)
    {
        if (!_block.IsEmpty)
        {
            *LengthAddress += length;
        }

        if (!isWhole && Checks.IsEnabled)
        {
            Checks.Fail($"A MemoryString of {Capacity} bytes is full, so the end of what was added to it is left out.");
        }

        return isWhole;
    }
}
