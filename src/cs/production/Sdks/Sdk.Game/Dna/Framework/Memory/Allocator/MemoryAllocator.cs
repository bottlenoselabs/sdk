// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

[PublicAPI]
public readonly unsafe struct MemoryAllocator : IEquatable<MemoryAllocator>, IDisposable
{
    public const int DefaultAlignment = 16;

    private readonly int _id;
    private readonly int _generation;

    internal MemoryAllocator(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistryFunctions.GetAllocator(id).Generation;
    }

    public bool IsAlive => MemoryRegistryFunctions.IsAllocatorAlive(_id, _generation);

    public StringName Name => IsAlive ? State.Name : default;

    public MemoryBudget Budget => IsAlive ? new MemoryBudget(State.BudgetId) : default;

    public long AllocatedBytes => IsAlive ? Volatile.Read(ref State.AllocatedBytes) : 0;

    public long LiveCount => IsAlive ? Volatile.Read(ref State.LiveCount) : 0;

    internal int Id => _id;

    private ref MemoryAllocatorState State => ref MemoryRegistryFunctions.GetAllocator(_id);

    public static bool operator ==(MemoryAllocator left, MemoryAllocator right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryAllocator left, MemoryAllocator right)
    {
        return !left.Equals(right);
    }

    public MemoryBlock Allocate(
        int size,
        int alignment = DefaultAlignment,
        MemoryCallSite callSite = default)
    {
        if (!CheckAlive() || !CheckRequest(size, alignment, callSite))
        {
            return default;
        }

        var address = MemoryAllocatorFunctions.AllocateFrom(_id, (nuint)size, (nuint)alignment, callSite.Id);
        if (address == null)
        {
            Checks.Fail("The allocator '{0}' couldn't get {1} bytes at {2}."u8, State.Name, size, callSite);
            return default;
        }

        return new MemoryBlock(address, size, _id, 0);
    }

    public MemoryBlock Allocate<T>(
        int count,
        MemoryCallSite callSite = default)
        where T : unmanaged
    {
        return Allocate(MemoryAllocatorFunctions.GetSize<T>(count), DefaultAlignment, callSite);
    }

    public MemoryBlock Reallocate(
        in MemoryBlock block,
        int size,
        int alignment = DefaultAlignment,
        MemoryCallSite callSite = default)
    {
        if (block.IsEmpty)
        {
            return Allocate(size, alignment, callSite);
        }

        if (!CheckAlive() || !CheckRequest(size, alignment, callSite) || !CheckOwn(block, callSite))
        {
            return default;
        }

        var address = MemoryAllocatorFunctions.ReallocateFrom(_id, block.Address, (nuint)block.Length, (nuint)size, (nuint)alignment, callSite.Id);
        if (address == null)
        {
            Checks.Fail("The allocator '{0}' couldn't grow a block from {1} to {2} bytes at {3}."u8, State.Name, block.Length, size, callSite);
            return default;
        }

        return new MemoryBlock(address, size, _id, 0);
    }

    public void Free(
        in MemoryBlock block,
        MemoryCallSite callSite = default)
    {
        if (block.IsEmpty || !CheckAlive() || !CheckOwn(block, callSite))
        {
            return;
        }

        if (!MemoryAllocatorFunctions.FreeFrom(_id, block.Address, (nuint)block.Length, callSite.Id))
        {
            Checks.Fail("A block was given back to the allocator '{0}' at {1} that it isn't lending: it was given back already, or it's from another allocator."u8, State.Name, callSite);
        }
    }

    public void Dispose()
    {
        if (!IsAlive)
        {
            return;
        }

        MemoryAllocatorFunctions.ReportLeaks(_id);
        MemoryRegistryFunctions.RemoveAllocator(_id);
    }

    public bool Equals(MemoryAllocator other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryAllocator other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    internal static MemoryAllocator Create(MemoryBudget budget, StringName name)
    {
        var id = MemoryAllocatorFunctions.Create(budget, 0, name, 0);
        return id == 0 ? default : new MemoryAllocator(id);
    }

    private bool CheckAlive()
    {
        if (IsAlive)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail("A memory allocator was used after it was disposed of, or before it was made."u8);
        }

        return false;
    }

    private bool CheckRequest(
        int size,
        int alignment,
        MemoryCallSite callSite)
    {
        if (MemoryAllocatorFunctions.IsValidRequest(size, alignment))
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail("The allocator '{0}' was asked for {1} bytes aligned to {2} at {3}: sizes can't be negative, and alignments are powers of two up to {4}."u8, State.Name, size, alignment, callSite, MemoryAllocatorFunctions.MaximumAlignment);
        }

        return false;
    }

    private bool CheckOwn(in MemoryBlock block, MemoryCallSite callSite)
    {
        if (!Checks.IsEnabled || block.AllocatorId == _id)
        {
            return true;
        }

        Checks.Fail("A block of another allocator was given to the allocator '{0}' at {1}."u8, State.Name, callSite);
        return false;
    }
}
