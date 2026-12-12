// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.Memory.Allocators;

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
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        var block = AllocateUninitialized(size, alignment, callerFile, callerLine);
        if (!block.IsEmpty)
        {
            NativeMemory.Clear(block.Address, (nuint)size);
        }

        return block;
    }

    public MemoryBlock Allocate<T>(
        int count,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
        where T : unmanaged
    {
        return Allocate(MemoryAllocators.GetSize<T>(count), DefaultAlignment, callerFile, callerLine);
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

        if (block.AllocatorId == _id)
        {
            FreeLarge(block, callerFile, callerLine);
            return;
        }

        ref var owner = ref MemoryRegistry.GetAllocator(block.AllocatorId);
        if (owner.ParentId != _id || owner.IsAlive == 0)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"A block of another allocator was given back to the heap '{State.Name}' at {callerFile}:{callerLine}.");
            }

            return;
        }

        new MemoryPool(block.AllocatorId).Free(block.Address, callerFile, callerLine, _id, block.Length);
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
        ReadOnlySpan<char> name,
        int cacheLineSize)
    {
        var id = MemoryAllocators.Create(memoryId, budget, MemoryAllocatorKind.Heap, name, 0);
        if (id == 0)
        {
            return default;
        }

        Span<char> className = stackalloc char[Name.MaximumLength];
        ref var state = ref MemoryRegistry.GetAllocator(id);
        for (var i = 0; i < ClassCount; i++)
        {
            var classSize = SmallestClassSize << i;
            _ = classSize.TryFormat(className, out var length, provider: CultureInfo.InvariantCulture);
            state.ChildIds[i] = MemoryPool.Create(memoryId, budget, className[..length], classSize, Math.Min(classSize, cacheLineSize), id).Id;
        }

        state.ChildCount = ClassCount;
        return new MemoryHeap(id);
    }

    internal MemoryBlock AllocateUninitialized(
        int size,
        int alignment,
        string callerFile,
        int callerLine)
    {
        if (!CheckAlive())
        {
            return default;
        }

        if (size < 0 || !MemoryAllocators.IsPowerOfTwo(alignment) || alignment > MemoryPages.PageSize)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"The heap '{State.Name}' was asked for {size} bytes aligned to {alignment} at {callerFile}:{callerLine}: sizes can't be negative, and alignments are powers of two up to a page.");
            }

            return default;
        }

        ref var state = ref State;
        var classIndex = GetClassIndex(size, alignment);
        if (classIndex < 0)
        {
            return AllocateLarge(size, callerFile, callerLine);
        }

        var pool = new MemoryPool(state.ChildIds[classIndex]);
        if (MemoryRegistry.GetAllocator(pool.Id).Alignment < alignment)
        {
            return AllocateLarge(size, callerFile, callerLine);
        }

        var address = pool.AllocateUninitialized(callerFile, callerLine, _id, size);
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
        string callerFile,
        int callerLine)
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

            Checks.Fail($"The heap '{state.Name}' couldn't get {size} bytes at {callerFile}:{callerLine}.");
            return default;
        }

        _ = Interlocked.Add(ref state.CommittedBytes, (long)spanSize);
        MemoryAllocators.AddAllocated(ref state, size);
        var callSite = MemoryAllocators.GetCallSite(ref state, callerFile, callerLine);
        if (Checks.IsEnabled)
        {
            MemoryAllocators.Track(_id, address, callSite);
        }

        MemoryAllocators.Record(ref state, _id, MemoryEventKind.Allocate, size, callSite);
        return new MemoryBlock(address, size, _id, 0);
    }

    private void FreeLarge(
        in MemoryBlock block,
        string callerFile,
        int callerLine)
    {
        ref var state = ref State;
        if (Checks.IsEnabled && !MemoryAllocators.Untrack(_id, block.Address))
        {
            Checks.Fail($"A block was given back to the heap '{state.Name}' at {callerFile}:{callerLine} that it isn't lending: it was given back already, or it's from another allocator.");
            return;
        }

        var budget = MemoryAllocators.GetBudget(ref state);
        var spanSize = MemoryPages.RoundUp((nuint)Math.Max(block.Length, 1));
        budget.Decommit(block.Address, spanSize);
        budget.ReturnSpan(block.Address, spanSize);
        _ = Interlocked.Add(ref state.CommittedBytes, -(long)spanSize);
        MemoryAllocators.AddFreed(ref state, block.Length);
        MemoryAllocators.Record(ref state, _id, MemoryEventKind.Free, block.Length, MemoryAllocators.GetCallSite(ref state, callerFile, callerLine));
    }

    private bool CheckAlive()
    {
        if (IsAlive)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail("A memory heap was used after it was disposed of, or before it was made.");
        }

        return false;
    }
}
