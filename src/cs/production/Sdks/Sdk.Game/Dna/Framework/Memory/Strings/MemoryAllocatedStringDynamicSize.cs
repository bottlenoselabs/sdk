// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Strings;

[PublicAPI]
public readonly unsafe struct MemoryAllocatedStringDynamicSize : IEquatable<MemoryAllocatedStringDynamicSize>, ISpanFormattable, IUtf8SpanFormattable, IDisposable
{
    public const int DefaultCapacity = 32;

    private readonly MemoryAllocator _allocator;
    private readonly MemoryBlock _header;

    private MemoryAllocatedStringDynamicSize(MemoryAllocator allocator, MemoryBlock header)
    {
        _allocator = allocator;
        _header = header;
    }

    public int Capacity => _header.IsEmpty ? 0 : State.Data.Length;

    public int Length => _header.IsEmpty ? 0 : State.Length;

    public bool IsEmpty => Length == 0;

    public bool IsAlive => !_header.IsEmpty && _allocator.IsAlive;

    private ref MemoryAllocatedStringDynamicSizeState State => ref Unsafe.AsRef<MemoryAllocatedStringDynamicSizeState>(_header.Address);

    public static bool operator ==(MemoryAllocatedStringDynamicSize left, MemoryAllocatedStringDynamicSize right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryAllocatedStringDynamicSize left, MemoryAllocatedStringDynamicSize right)
    {
        return !left.Equals(right);
    }

    public static MemoryAllocatedStringDynamicSize Create(
        MemoryAllocator allocator,
        int capacity = DefaultCapacity,
        MemoryCallSite callSite = default)
    {
        if (capacity < 0)
        {
            Checks.Fail($"A MemoryAllocatedStringDynamicSize was asked for a capacity of {capacity} bytes at {callSite}.");
            return default;
        }

        var header = allocator.Allocate(sizeof(MemoryAllocatedStringDynamicSizeState), MemoryAllocator.DefaultAlignment, callSite);
        if (header.IsEmpty)
        {
            return default;
        }

        var data = allocator.Allocate(Math.Max(capacity, 1), 1, callSite);
        if (data.IsEmpty)
        {
            allocator.Free(header, callSite);
            return default;
        }

        ref var state = ref Unsafe.AsRef<MemoryAllocatedStringDynamicSizeState>(header.Address);
        state.Data = data;
        state.Length = 0;
        return new MemoryAllocatedStringDynamicSize(allocator, header);
    }

    public ReadOnlySpan<byte> AsUtf8()
    {
        return _header.IsEmpty ? default : new ReadOnlySpan<byte>(State.Data.Address, State.Length);
    }

    public void Clear()
    {
        if (!_header.IsEmpty)
        {
            State.Length = 0;
        }
    }

    public bool Append(ReadOnlySpan<byte> utf8)
    {
        _ = Reserve(utf8.Length);
        var length = MemoryUtf8.Write(utf8, GetFree(), out var isWhole);
        return Advance(length, isWhole);
    }

    public bool Append<T>(T value, ReadOnlySpan<char> format = default)
        where T : IUtf8SpanFormattable
    {
        var length = MemoryUtf8.Write(value, format, GetFree(), out var isWhole);
        while (!isWhole && Reserve(Math.Max(Capacity, DefaultCapacity)))
        {
            length = MemoryUtf8.Write(value, format, GetFree(), out isWhole);
        }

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


    public bool Equals(MemoryAllocatedStringDynamicSize other)
    {
        return AsUtf8().SequenceEqual(other.AsUtf8());
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryAllocatedStringDynamicSize other && Equals(other);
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
            _allocator.Free(State.Data);
            _allocator.Free(_header);
        }
    }

    private bool Reserve(int count)
    {
        if (_header.IsEmpty)
        {
            return false;
        }

        ref var state = ref State;
        var needed = (long)state.Length + count;
        if (needed <= state.Data.Length)
        {
            return true;
        }

        var capacity = (int)Math.Min(Math.Max(needed, (long)state.Data.Length * 2), int.MaxValue);
        var data = _allocator.Allocate(capacity, 1);
        if (data.IsEmpty)
        {
            return false;
        }

        new ReadOnlySpan<byte>(state.Data.Address, state.Length).CopyTo(data.Bytes);
        _allocator.Free(state.Data);
        state.Data = data;
        return true;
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
        _ = Reserve(template.Length);
        var length = MemoryUtf8.Format(GetFree(), template, valueCount, value0, value1, value2, value3, out var isWhole);
        while (!isWhole && Reserve(Math.Max(Capacity, DefaultCapacity)))
        {
            length = MemoryUtf8.Format(GetFree(), template, valueCount, value0, value1, value2, value3, out isWhole);
        }

        return Advance(length, isWhole);
    }

    private Span<byte> GetFree()
    {
        return _header.IsEmpty ? default : new Span<byte>(State.Data.Address + State.Length, State.Data.Length - State.Length);
    }

    private bool Advance(int length, bool isWhole)
    {
        if (!_header.IsEmpty)
        {
            State.Length += length;
        }

        if (!isWhole && Checks.IsEnabled)
        {
            Checks.Fail($"A MemoryAllocatedStringDynamicSize of {Capacity} bytes couldn't grow, as its allocator had no more memory, so the end of what was added to it is left out.");
        }

        return isWhole;
    }
}
