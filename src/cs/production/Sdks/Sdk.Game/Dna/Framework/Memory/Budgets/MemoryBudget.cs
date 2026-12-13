// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Budgets;

[PublicAPI]
public readonly unsafe struct MemoryBudget : IEquatable<MemoryBudget>, IUtf8SpanFormattable
{
    private const nuint MinimumRegionSize = 64 * 1024 * 1024;

    private readonly int _id;
    private readonly int _generation;

    internal MemoryBudget(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistry.GetBudget(id).Generation;
    }

    public bool IsAlive => _id > 0 && State.IsAlive != 0 && State.Generation == _generation;

    public Name Name => IsAlive ? State.Name : default;

    public long Limit => IsAlive ? Volatile.Read(ref State.Limit) : 0;

    public long Committed => IsAlive ? Volatile.Read(ref State.Committed) : 0;

    public long Peak => IsAlive ? Volatile.Read(ref State.Peak) : 0;

    public bool IsOver => IsAlive && Volatile.Read(ref State.IsOver) != 0;

    public long OverCount => IsAlive ? Volatile.Read(ref State.OverCount) : 0;

    public bool IsMeasured => IsAlive && State.IsMeasured != 0;

    internal int Id => _id;

    internal ref MemoryBudgetState State => ref MemoryRegistry.GetBudget(_id);

    public static bool operator ==(MemoryBudget left, MemoryBudget right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryBudget left, MemoryBudget right)
    {
        return !left.Equals(right);
    }

    public bool Equals(MemoryBudget other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryBudget other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    public bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        return Name.TryFormat(utf8Destination, out bytesWritten, format, provider);
    }

    internal static MemoryBudget Create(
        int memoryId,
        Name name,
        long limit,
        bool isMeasured)
    {
        var id = MemoryRegistry.AddBudget();
        if (id == 0)
        {
            return default;
        }

        ref var state = ref MemoryRegistry.GetBudget(id);
        state.MemoryId = memoryId;
        state.Name = name;
        state.Limit = limit;
        state.IsMeasured = isMeasured ? 1 : 0;
        state.RegionSize = MemoryPages.RoundUp(Math.Max((nuint)limit, MinimumRegionSize));
        return new MemoryBudget(id);
    }

    internal void Destroy()
    {
        ref var state = ref State;
        for (var i = 0; i < state.RegionCount; i++)
        {
            ref var region = ref state.Regions[i];
            MemoryPages.Release(region.Start, region.Size);
        }

        MemoryRegistry.RemoveBudget(_id);
    }

    internal void SetMeasured(long committed)
    {
        Account(committed - Volatile.Read(ref State.Committed));
    }

    internal byte* TakeSpan(nuint size)
    {
        ref var state = ref State;
        size = MemoryPages.RoundUp(size);
        state.Lock.Enter();
        try
        {
            for (var i = 0; i < state.FreeSpanCount; i++)
            {
                ref var span = ref state.FreeSpans[i];
                if (span.Size >= size && span.Size <= size * 2)
                {
                    var start = span.Start;
                    span = state.FreeSpans[--state.FreeSpanCount];
                    return start;
                }
            }

            for (var i = 0; i < state.RegionCount; i++)
            {
                ref var region = ref state.Regions[i];
                if (region.Size - region.Used >= size)
                {
                    var start = region.Start + region.Used;
                    region.Used += size;
                    return start;
                }
            }

            if (state.RegionCount == MemoryBudgetState.MaximumRegionCount)
            {
                return null;
            }

            var regionSize = Math.Max(state.RegionSize, size);
            var address = MemoryPages.Reserve(regionSize);
            if (address == null)
            {
                return null;
            }

            ref var added = ref state.Regions[state.RegionCount++];
            added.Start = address;
            added.Size = regionSize;
            added.Used = size;
            return address;
        }
        finally
        {
            state.Lock.Exit();
        }
    }

    internal void ReturnSpan(byte* start, nuint size)
    {
        ref var state = ref State;
        state.Lock.Enter();
        if (state.FreeSpanCount < MemoryBudgetState.MaximumFreeSpanCount)
        {
            ref var span = ref state.FreeSpans[state.FreeSpanCount++];
            span.Start = start;
            span.Size = MemoryPages.RoundUp(size);
        }

        state.Lock.Exit();
    }

    internal bool Commit(byte* start, nuint size)
    {
        if (!MemoryPages.Commit(start, size))
        {
            return false;
        }

        Account((long)size);
        return true;
    }

    internal void Release(
        byte* start,
        nuint size,
        nuint committed)
    {
        MemoryPages.Release(start, size);
        Account(-(long)committed);
    }

    internal void Decommit(byte* start, nuint size)
    {
        MemoryPages.Decommit(start, size);
        Account(-(long)size);
    }

    private void Account(long change)
    {
        ref var state = ref State;
        var committed = Interlocked.Add(ref state.Committed, change);
        var peak = Volatile.Read(ref state.Peak);
        while (committed > peak)
        {
            var seen = Interlocked.CompareExchange(ref state.Peak, committed, peak);
            if (seen == peak)
            {
                break;
            }

            peak = seen;
        }

        var limit = Volatile.Read(ref state.Limit);
        if (committed > limit && Interlocked.CompareExchange(ref state.IsOver, 1, 0) == 0)
        {
            _ = Interlocked.Increment(ref state.OverCount);
            _ = Interlocked.Increment(ref MemoryRegistry.GetInstance(state.MemoryId).OverBudgetCount);
            var memory = MemoryManager.FromId(state.MemoryId);
            if (memory.IsAlive)
            {
                memory.OnOverBudget(this, committed);
            }
        }
        else if (committed <= limit && Interlocked.CompareExchange(ref state.IsOver, 0, 1) == 1)
        {
            _ = Interlocked.Decrement(ref MemoryRegistry.GetInstance(state.MemoryId).OverBudgetCount);
        }
    }
}
