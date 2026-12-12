// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Memory.Allocators;

[PublicAPI]
public readonly unsafe struct MemoryPool : IEquatable<MemoryPool>, IDisposable
{
    private readonly int _id;
    private readonly int _generation;

    internal MemoryPool(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistry.GetAllocator(id).Generation;
    }

    public bool IsAlive => MemoryRegistry.IsAllocatorAlive(_id, _generation);

    public Name Name => IsAlive ? State.Name : default;

    public int BlockSize => IsAlive ? State.BlockSize : 0;

    public long LiveCount => IsAlive ? Volatile.Read(ref State.LiveCount) : 0;

    internal int Id => _id;

    private ref MemoryAllocatorState State => ref MemoryRegistry.GetAllocator(_id);

    public static bool operator ==(MemoryPool left, MemoryPool right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryPool left, MemoryPool right)
    {
        return !left.Equals(right);
    }

    public MemoryBlock Allocate(
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        if (!CheckAlive())
        {
            return default;
        }

        var address = AllocateUninitialized(callerFile, callerLine);
        if (address == null)
        {
            return default;
        }

        var size = State.BlockSize;
        NativeMemory.Clear(address, (nuint)size);
        return new MemoryBlock(address, size, _id, 0);
    }

    public void Free(
        in MemoryBlock block,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        if (block.IsEmpty || !CheckAlive())
        {
            return;
        }

        if (Checks.IsEnabled && block.AllocatorId != _id)
        {
            Checks.Fail($"A block of another allocator was given back to the pool '{State.Name}' at {callerFile}:{callerLine}.");
            return;
        }

        Free(block.Address, callerFile, callerLine);
    }

    public void Dispose()
    {
        if (!IsAlive)
        {
            return;
        }

        MemoryAllocators.ReportLeaks(_id);
        MemoryPoolOperations.Destroy(ref State);
        MemoryRegistry.RemoveAllocator(_id);
    }

    public bool Equals(MemoryPool other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryPool other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    internal static MemoryPool Create(
        int memoryId,
        MemoryBudget budget,
        ReadOnlySpan<char> name,
        int blockSize,
        int alignment,
        int parentId)
    {
        if (blockSize <= 0 || !MemoryAllocators.IsPowerOfTwo(alignment) || alignment > MemoryPages.PageSize)
        {
            Checks.Fail($"The pool '{name}' was asked for blocks of {blockSize} bytes aligned to {alignment}: sizes are positive, and alignments are powers of two up to a page.");
            return default;
        }

        var id = MemoryAllocators.Create(memoryId, budget, MemoryAllocatorKind.Pool, name, parentId);
        if (id == 0)
        {
            return default;
        }

        MemoryPoolOperations.Initialize(ref MemoryRegistry.GetAllocator(id), blockSize, alignment);
        return new MemoryPool(id);
    }

    internal byte* AllocateUninitialized(
        string callerFile,
        int callerLine,
        int eventAllocatorId = 0,
        int eventSize = 0)
    {
        ref var state = ref State;
        var address = MemoryPoolOperations.Allocate(ref state);
        if (address == null)
        {
            Checks.Fail($"The pool '{state.Name}' couldn't get memory for a block of {state.BlockSize} bytes at {callerFile}:{callerLine}.");
            return null;
        }

        var callSite = MemoryAllocators.GetCallSite(ref state, callerFile, callerLine);
        if (Checks.IsEnabled)
        {
            MemoryAllocators.Track(_id, address, callSite);
        }

        MemoryAllocators.Record(ref state, eventAllocatorId == 0 ? _id : eventAllocatorId, MemoryEventKind.Allocate, eventAllocatorId == 0 ? state.BlockSize : eventSize, callSite);
        return address;
    }

    internal void Free(
        byte* address,
        string callerFile,
        int callerLine,
        int eventAllocatorId = 0,
        int eventSize = 0)
    {
        ref var state = ref State;
        if (Checks.IsEnabled && !MemoryAllocators.Untrack(_id, address))
        {
            Checks.Fail($"A block was given back to the pool '{state.Name}' at {callerFile}:{callerLine} that it isn't lending: it was given back already, or it's from another allocator.");
            return;
        }

        MemoryPoolOperations.Free(ref state, address);
        MemoryAllocators.Record(ref state, eventAllocatorId == 0 ? _id : eventAllocatorId, MemoryEventKind.Free, eventAllocatorId == 0 ? state.BlockSize : eventSize, MemoryAllocators.GetCallSite(ref state, callerFile, callerLine));
    }

    private bool CheckAlive()
    {
        if (IsAlive)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail("A memory pool was used after it was disposed of, or before it was made.");
        }

        return false;
    }
}
