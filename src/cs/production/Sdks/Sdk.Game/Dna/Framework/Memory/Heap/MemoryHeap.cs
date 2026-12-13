// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

[PublicAPI]
public readonly unsafe struct MemoryHeap : IEquatable<MemoryHeap>, IDisposable
{
    public const int DefaultAlignment = 16;
    public const int RegionSize = (int)MemoryHeapFunctions.RegionSize;
    public const int LargestRegionBlockSize = (int)MemoryHeapFunctions.LargestChunkSize;

    private readonly int _id;
    private readonly int _generation;

    internal MemoryHeap(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistryFunctions.GetAllocator(id).Generation;
    }

    public bool IsAlive => MemoryRegistryFunctions.IsAllocatorAlive(_id, _generation);

    public StringName Name => IsAlive ? State.Name : default;

    internal int Id => _id;

    private ref MemoryAllocatorState State => ref MemoryRegistryFunctions.GetAllocator(_id);

    public static bool operator ==(MemoryHeap left, MemoryHeap right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryHeap left, MemoryHeap right)
    {
        return !left.Equals(right);
    }

    public MemoryBlock Allocate(
        int size,
        int alignment = DefaultAlignment,
        MemoryCallSite callSite = default)
    {
        if (!CheckAlive())
        {
            return default;
        }

        if (!MemoryAllocatorFunctions.IsValidRequest(size, alignment))
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("The heap '{0}' was asked for {1} bytes aligned to {2} at {3}: sizes can't be negative, and alignments are powers of two up to {4}."u8, State.Name, size, alignment, callSite, MemoryAllocatorFunctions.MaximumAlignment);
            }

            return default;
        }

        return MemoryHeapFunctions.IsInRegion((nuint)size, (nuint)alignment)
            ? AllocateFromRegion(size, alignment, callSite)
            : AllocateFromSource(size, alignment, callSite);
    }

    public MemoryBlock Allocate<T>(
        int count,
        MemoryCallSite callSite = default)
        where T : unmanaged
    {
        return Allocate(MemoryAllocatorFunctions.GetSize<T>(count), DefaultAlignment, callSite);
    }

    public void Free(
        in MemoryBlock block,
        MemoryCallSite callSite = default)
    {
        if (block.IsEmpty || !CheckAlive())
        {
            return;
        }

        ref var state = ref State;
        if (block.AllocatorId == _id)
        {
            FreeFromRegion(block, callSite);
        }
        else if (block.AllocatorId == state.SourceId)
        {
            FreeFromSource(block, callSite);
        }
        else if (Checks.IsEnabled)
        {
            Checks.Fail("A block of another allocator was given back to the heap '{0}' at {1}."u8, state.Name, callSite);
        }
    }

    public void Dispose()
    {
        if (!IsAlive)
        {
            return;
        }

        MemoryAllocatorFunctions.ReportLeaks(_id);
        MemoryAllocatorFunctions.Destroy(_id);
    }

    public bool Equals(MemoryHeap other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryHeap other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    internal static MemoryHeap Create(
        MemoryAllocator source,
        StringName name)
    {
        var id = MemoryAllocatorFunctions.Create(source.Budget, source.Id, name, 0);
        return id == 0 ? default : new MemoryHeap(id);
    }

    private MemoryBlock AllocateFromRegion(
        int size,
        int alignment,
        MemoryCallSite callSite)
    {
        ref var state = ref State;
        var address = MemoryHeapFunctions.Allocate(ref state, (nuint)size, (nuint)alignment);
        if (address == null)
        {
            Checks.Fail("The heap '{0}' couldn't get {1} bytes at {2}."u8, state.Name, size, callSite);
            return default;
        }

        MemoryAllocatorFunctions.AddAllocated(ref state, size);
        if (Checks.IsEnabled)
        {
            MemoryAllocatorFunctions.Track(_id, address, callSite.Id);
        }

        MemoryAllocatorFunctions.Record(ref state, _id, MemoryEventKind.Allocate, size, callSite.Id);
        return new MemoryBlock(address, size, _id, 0);
    }

    private MemoryBlock AllocateFromSource(
        int size,
        int alignment,
        MemoryCallSite callSite)
    {
        ref var state = ref State;
        var address = MemoryAllocatorFunctions.AllocateFrom(state.SourceId, (nuint)size, (nuint)alignment, callSite.Id);
        if (address == null)
        {
            Checks.Fail("The heap '{0}' couldn't get {1} bytes at {2}."u8, state.Name, size, callSite);
            return default;
        }

        MemoryAllocatorFunctions.AddAllocated(ref state, size);
        return new MemoryBlock(address, size, state.SourceId, 0);
    }

    private void FreeFromRegion(
        in MemoryBlock block,
        MemoryCallSite callSite)
    {
        ref var state = ref State;
        if (Checks.IsEnabled && !MemoryAllocatorFunctions.Untrack(_id, block.Address))
        {
            Checks.Fail("A block was given back to the heap '{0}' at {1} that it isn't lending: it was given back already, or it's from another allocator."u8, state.Name, callSite);
            return;
        }

        MemoryHeapFunctions.Free(ref state, block.Address);
        MemoryAllocatorFunctions.AddFreed(ref state, block.Length);
        MemoryAllocatorFunctions.Record(ref state, _id, MemoryEventKind.Free, block.Length, callSite.Id);
    }

    private void FreeFromSource(
        in MemoryBlock block,
        MemoryCallSite callSite)
    {
        ref var state = ref State;
        if (!MemoryAllocatorFunctions.FreeFrom(state.SourceId, block.Address, (nuint)block.Length, callSite.Id))
        {
            Checks.Fail("A block was given back to the heap '{0}' at {1} that it isn't lending: it was given back already, or it's from another allocator."u8, state.Name, callSite);
            return;
        }

        MemoryAllocatorFunctions.AddFreed(ref state, block.Length);
    }

    private bool CheckAlive()
    {
        if (IsAlive)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail("A memory heap was used after it was disposed of, or before it was made."u8);
        }

        return false;
    }
}
