// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Memory.Strings;

[PublicAPI]
public readonly unsafe struct MemoryStringFixedSize : IEquatable<MemoryStringFixedSize>, ISpanFormattable, IUtf8SpanFormattable, IDisposable
{
    private readonly MemoryAllocator _allocator;
    private readonly MemoryBlock _block;

    private MemoryStringFixedSize(MemoryAllocator allocator, MemoryBlock block)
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

    public static bool operator ==(MemoryStringFixedSize left, MemoryStringFixedSize right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryStringFixedSize left, MemoryStringFixedSize right)
    {
        return !left.Equals(right);
    }

    public static MemoryStringFixedSize Create(
        MemoryAllocator allocator,
        int capacity,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        if (capacity < 0 || capacity > int.MaxValue - sizeof(int))
        {
            Checks.Fail($"A MemoryStringFixedSize was asked for a capacity of {capacity} bytes at {callerFile}:{callerLine}.");
            return default;
        }

        var block = allocator.Allocate(capacity + sizeof(int), sizeof(int), callerFile, callerLine);
        return block.IsEmpty ? default : new MemoryStringFixedSize(allocator, block);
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

    public bool Append([InterpolatedStringHandlerArgument("")] ref MemoryStringFixedSizeHandler text)
    {
        return text.IsWhole;
    }

    public bool Equals(MemoryStringFixedSize other)
    {
        return AsUtf8().SequenceEqual(other.AsUtf8());
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryStringFixedSize other && Equals(other);
    }

    public override int GetHashCode()
    {
        return MemoryUtf8.GetHashCode(AsUtf8());
    }

    public override string ToString()
    {
        return MemoryUtf8.ToString(AsUtf8());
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
        return MemoryUtf8.TryFormat(AsUtf8(), destination, out charsWritten);
    }

    public bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        return MemoryUtf8.TryFormat(AsUtf8(), utf8Destination, out bytesWritten);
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
            Checks.Fail($"A MemoryStringFixedSize of {Capacity} bytes is full, so the end of what was added to it is left out.");
        }

        return isWhole;
    }
}
