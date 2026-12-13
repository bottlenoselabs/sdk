// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Strings;

[PublicAPI]
public readonly unsafe struct MemoryAllocatedStringFixedSize : IEquatable<MemoryAllocatedStringFixedSize>, ISpanFormattable, IUtf8SpanFormattable, IDisposable
{
    private readonly MemoryAllocator _allocator;
    private readonly MemoryBlock _block;

    private MemoryAllocatedStringFixedSize(MemoryAllocator allocator, MemoryBlock block)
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

    public static bool operator ==(MemoryAllocatedStringFixedSize left, MemoryAllocatedStringFixedSize right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryAllocatedStringFixedSize left, MemoryAllocatedStringFixedSize right)
    {
        return !left.Equals(right);
    }

    public static MemoryAllocatedStringFixedSize Create(
        MemoryAllocator allocator,
        int capacity,
        MemoryCallSite callSite = default)
    {
        if (capacity < 0 || capacity > int.MaxValue - sizeof(int))
        {
            Checks.Fail($"A MemoryAllocatedStringFixedSize was asked for a capacity of {capacity} bytes at {callSite}.");
            return default;
        }

        var block = allocator.Allocate(capacity + sizeof(int), sizeof(int), callSite);
        return block.IsEmpty ? default : new MemoryAllocatedStringFixedSize(allocator, block);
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


    public bool Equals(MemoryAllocatedStringFixedSize other)
    {
        return AsUtf8().SequenceEqual(other.AsUtf8());
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryAllocatedStringFixedSize other && Equals(other);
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
            Checks.Fail($"A MemoryAllocatedStringFixedSize of {Capacity} bytes is full, so the end of what was added to it is left out.");
        }

        return isWhole;
    }
}
