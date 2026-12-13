// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

[PublicAPI]
public readonly unsafe struct MemoryHeap : IEquatable<MemoryHeap>, IDisposable
{
    public const int DefaultAlignment = 16;
    public const int SmallestClassSize = 16;
    public const int LargestClassSize = 64 * 1024;

    private const int ClassCount = 13;

    private readonly int _id;
    private readonly int _generation;

    internal MemoryHeap(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistry.GetAllocator(id).Generation;
    }

    public bool IsAlive => MemoryRegistry.IsAllocatorAlive(_id, _generation);

    public Name Name => IsAlive ? State.Name : default;

    internal int Id => _id;

    private ref MemoryAllocatorState State => ref MemoryRegistry.GetAllocator(_id);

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
        var block = AllocateUninitialized(size, alignment, callSite);
        if (!block.IsEmpty)
        {
            NativeMemory.Clear(block.Address, (nuint)size);
        }

        return block;
    }

    public MemoryBlock Allocate<T>(
        int count,
        MemoryCallSite callSite = default)
        where T : unmanaged
    {
        return Allocate(MemoryAllocators.GetSize<T>(count), DefaultAlignment, callSite);
    }

    public void Free(
        in MemoryBlock block,
        MemoryCallSite callSite = default)
    {
        if (block.IsEmpty || !CheckAlive())
        {
            return;
        }

        if (block.AllocatorId == _id)
        {
            FreeLarge(block, callSite);
            return;
        }

        ref var owner = ref MemoryRegistry.GetAllocator(block.AllocatorId);
        if (owner.ParentId != _id || owner.IsAlive == 0)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("A block of another allocator was given back to the heap '{0}' at {1}."u8, State.Name, callSite);
            }

            return;
        }

        new MemoryPool(block.AllocatorId).Free(block.Address, callSite, _id, block.Length);
    }

    public void Dispose()
    {
        if (!IsAlive)
        {
            return;
        }

        ref var state = ref State;
        MemoryAllocators.ReportLeaks(_id, state.ChildIds[..state.ChildCount]);
        for (var i = 0; i < state.ChildCount; i++)
        {
            var child = state.ChildIds[i];
            MemoryPoolOperations.Destroy(ref MemoryRegistry.GetAllocator(child));
            MemoryRegistry.RemoveAllocator(child);
        }

        MemoryRegistry.RemoveAllocator(_id);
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
        int memoryId,
        MemoryBudget budget,
        Name name,
        int cacheLineSize)
    {
        var id = MemoryAllocators.Create(memoryId, budget, MemoryAllocatorKind.Heap, name, 0);
        if (id == 0)
        {
            return default;
        }

        ref var state = ref MemoryRegistry.GetAllocator(id);
        for (var i = 0; i < ClassCount; i++)
        {
            var classSize = SmallestClassSize << i;
            var className = default(Name);
            _ = className.Append(classSize);
            state.ChildIds[i] = MemoryPool.Create(memoryId, budget, className, classSize, Math.Min(classSize, cacheLineSize), id).Id;
        }

        state.ChildCount = ClassCount;
        return new MemoryHeap(id);
    }

    internal MemoryBlock AllocateUninitialized(
        int size,
        int alignment,
        MemoryCallSite callSite)
    {
        if (!CheckAlive())
        {
            return default;
        }

        if (size < 0 || !MemoryAllocators.IsPowerOfTwo(alignment) || alignment > MemoryPages.PageSize)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("The heap '{0}' was asked for {1} bytes aligned to {2} at {3}: sizes can't be negative, and alignments are powers of two up to a page."u8, State.Name, size, alignment, callSite);
            }

            return default;
        }

        ref var state = ref State;
        var classIndex = GetClassIndex(size, alignment);
        if (classIndex < 0)
        {
            return AllocateLarge(size, callSite);
        }

        var pool = new MemoryPool(state.ChildIds[classIndex]);
        if (MemoryRegistry.GetAllocator(pool.Id).Alignment < alignment)
        {
            return AllocateLarge(size, callSite);
        }

        var address = pool.AllocateUninitialized(callSite, _id, size);
        return address == null ? default : new MemoryBlock(address, size, pool.Id, 0);
    }

    private static int GetClassIndex(int size, int alignment)
    {
        var classSize = Math.Max(Math.Max(size, alignment), SmallestClassSize);
        if (classSize > LargestClassSize)
        {
            return -1;
        }

        return BitOperations.Log2(BitOperations.RoundUpToPowerOf2((uint)classSize)) - BitOperations.Log2(SmallestClassSize);
    }

    private MemoryBlock AllocateLarge(
        int size,
        MemoryCallSite callSite)
    {
        ref var state = ref State;
        var budget = MemoryAllocators.GetBudget(ref state);
        var spanSize = MemoryPages.RoundUp((nuint)Math.Max(size, 1));
        var address = budget.TakeSpan(spanSize);
        if (address == null || !budget.Commit(address, spanSize))
        {
            if (address != null)
            {
                budget.ReturnSpan(address, spanSize);
            }

            Checks.Fail("The heap '{0}' couldn't get {1} bytes at {2}."u8, state.Name, size, callSite);
            return default;
        }

        _ = Interlocked.Add(ref state.CommittedBytes, (long)spanSize);
        MemoryAllocators.AddAllocated(ref state, size);
        if (Checks.IsEnabled)
        {
            MemoryAllocators.Track(_id, address, callSite.Id);
        }

        MemoryAllocators.Record(ref state, _id, MemoryEventKind.Allocate, size, callSite.Id);
        return new MemoryBlock(address, size, _id, 0);
    }

    private void FreeLarge(
        in MemoryBlock block,
        MemoryCallSite callSite)
    {
        ref var state = ref State;
        if (Checks.IsEnabled && !MemoryAllocators.Untrack(_id, block.Address))
        {
            Checks.Fail("A block was given back to the heap '{0}' at {1} that it isn't lending: it was given back already, or it's from another allocator."u8, state.Name, callSite);
            return;
        }

        var budget = MemoryAllocators.GetBudget(ref state);
        var spanSize = MemoryPages.RoundUp((nuint)Math.Max(block.Length, 1));
        budget.Decommit(block.Address, spanSize);
        budget.ReturnSpan(block.Address, spanSize);
        _ = Interlocked.Add(ref state.CommittedBytes, -(long)spanSize);
        MemoryAllocators.AddFreed(ref state, block.Length);
        MemoryAllocators.Record(ref state, _id, MemoryEventKind.Free, block.Length, callSite.Id);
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
