// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine.Memory.Strings;

[PublicAPI]
public readonly unsafe struct MemoryStringDynamicSize : IEquatable<MemoryStringDynamicSize>, ISpanFormattable, IUtf8SpanFormattable, IDisposable
{
    public const int DefaultCapacity = 32;

    private readonly MemoryAllocator _allocator;
    private readonly MemoryBlock _header;

    private MemoryStringDynamicSize(MemoryAllocator allocator, MemoryBlock header)
    {
        _allocator = allocator;
        _header = header;
    }

    public int Capacity => _header.IsEmpty ? 0 : State.Data.Length;

    public int Length => _header.IsEmpty ? 0 : State.Length;

    public bool IsEmpty => Length == 0;

    public bool IsAlive => !_header.IsEmpty && _allocator.IsAlive;

    private ref MemoryStringDynamicSizeState State => ref Unsafe.AsRef<MemoryStringDynamicSizeState>(_header.Address);

    public static bool operator ==(MemoryStringDynamicSize left, MemoryStringDynamicSize right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryStringDynamicSize left, MemoryStringDynamicSize right)
    {
        return !left.Equals(right);
    }

    public static MemoryStringDynamicSize Create(
        MemoryAllocator allocator,
        int capacity = DefaultCapacity,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        if (capacity < 0)
        {
            Checks.Fail($"A MemoryStringDynamicSize was asked for a capacity of {capacity} bytes at {callerFile}:{callerLine}.");
            return default;
        }

        var header = allocator.Allocate(sizeof(MemoryStringDynamicSizeState), MemoryAllocator.DefaultAlignment, callerFile, callerLine);
        if (header.IsEmpty)
        {
            return default;
        }

        var data = allocator.Allocate(Math.Max(capacity, 1), 1, callerFile, callerLine);
        if (data.IsEmpty)
        {
            allocator.Free(header, callerFile, callerLine);
            return default;
        }

        ref var state = ref Unsafe.AsRef<MemoryStringDynamicSizeState>(header.Address);
        state.Data = data;
        state.Length = 0;
        return new MemoryStringDynamicSize(allocator, header);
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

    public bool Append(ReadOnlySpan<char> text)
    {
        _ = Reserve(Encoding.UTF8.GetByteCount(text));
        var length = MemoryUtf8.Write(text, GetFree(), out var isWhole);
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

    public bool Append([InterpolatedStringHandlerArgument("")] ref MemoryStringDynamicSizeHandler text)
    {
        return text.IsWhole;
    }

    public bool Equals(MemoryStringDynamicSize other)
    {
        return AsUtf8().SequenceEqual(other.AsUtf8());
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryStringDynamicSize other && Equals(other);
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
            Checks.Fail($"A MemoryStringDynamicSize of {Capacity} bytes couldn't grow, as its allocator had no more memory, so the end of what was added to it is left out.");
        }

        return isWhole;
    }
}
