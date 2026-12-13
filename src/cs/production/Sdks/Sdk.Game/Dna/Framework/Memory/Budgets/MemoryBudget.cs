// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

[PublicAPI]
public readonly struct MemoryBudget : IEquatable<MemoryBudget>, IUtf8SpanFormattable
{
    private readonly int _id;
    private readonly int _generation;

    internal MemoryBudget(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistryFunctions.GetBudget(id).Generation;
    }

    public bool IsAlive => _id > 0 && State.IsAlive != 0 && State.Generation == _generation;

    public StringName Name => IsAlive ? State.Name : default;

    public long Limit => IsAlive ? Volatile.Read(ref State.Limit) : 0;

    public long Allocated => IsAlive ? Volatile.Read(ref State.Allocated) : 0;

    public long Peak => IsAlive ? Volatile.Read(ref State.Peak) : 0;

    public bool IsOver => IsAlive && Volatile.Read(ref State.IsOver) != 0;

    public long OverCount => IsAlive ? Volatile.Read(ref State.OverCount) : 0;

    public bool IsMeasured => IsAlive && State.IsMeasured != 0;

    internal int Id => _id;

    internal ref MemoryBudgetState State => ref MemoryRegistryFunctions.GetBudget(_id);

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
        StringName name,
        long limit,
        bool isMeasured)
    {
        var id = MemoryRegistryFunctions.AddBudget();
        if (id == 0)
        {
            return default;
        }

        ref var state = ref MemoryRegistryFunctions.GetBudget(id);
        state.Name = name;
        state.Limit = limit;
        state.IsMeasured = isMeasured ? 1 : 0;
        return new MemoryBudget(id);
    }

    internal void Destroy()
    {
        MemoryRegistryFunctions.RemoveBudget(_id);
    }

    internal void SetMeasured(long allocated)
    {
        Add(allocated - Volatile.Read(ref State.Allocated));
    }

    internal void Add(long change)
    {
        ref var state = ref State;
        var allocated = Interlocked.Add(ref state.Allocated, change);
        var peak = Volatile.Read(ref state.Peak);
        while (allocated > peak)
        {
            var seen = Interlocked.CompareExchange(ref state.Peak, allocated, peak);
            if (seen == peak)
            {
                break;
            }

            peak = seen;
        }

        var limit = Volatile.Read(ref state.Limit);
        if (allocated > limit && Interlocked.CompareExchange(ref state.IsOver, 1, 0) == 0)
        {
            _ = Interlocked.Increment(ref state.OverCount);
            _ = Interlocked.Increment(ref MemoryRegistryFunctions.GetState().OverBudgetCount);
            if (Memory.IsInitialized)
            {
                Memory.OnOverBudget(this, allocated);
            }
        }
        else if (allocated <= limit && Interlocked.CompareExchange(ref state.IsOver, 0, 1) == 1)
        {
            _ = Interlocked.Decrement(ref MemoryRegistryFunctions.GetState().OverBudgetCount);
        }
    }
}
