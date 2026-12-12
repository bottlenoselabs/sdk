// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Memory.Allocators;

[PublicAPI]
public readonly unsafe struct MemoryFrame : IEquatable<MemoryFrame>
{
    public const int DefaultAlignment = 16;

    private readonly int _id;
    private readonly int _generation;

    internal MemoryFrame(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistry.GetAllocator(id).Generation;
    }

    public bool IsAlive => MemoryRegistry.IsAllocatorAlive(_id, _generation);

    public Name Name => IsAlive ? State.Name : default;

    public long FrameNumber => IsAlive ? Volatile.Read(ref MemoryRegistry.GetInstance(State.MemoryId).Frame) : 0;

    internal int Id => _id;

    private ref MemoryAllocatorState State => ref MemoryRegistry.GetAllocator(_id);

    public static bool operator ==(MemoryFrame left, MemoryFrame right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryFrame left, MemoryFrame right)
    {
        return !left.Equals(right);
    }

    public MemoryBlock Allocate(
        int size,
        int alignment = DefaultAlignment,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        return Allocate(size, alignment, isForNextFrame: false, callerFile, callerLine);
    }

    public MemoryBlock AllocateForNextFrame(
        int size,
        int alignment = DefaultAlignment,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        return Allocate(size, alignment, isForNextFrame: true, callerFile, callerLine);
    }

    public Span<T> Allocate<T>(
        int count,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
        where T : unmanaged
    {
        return Allocate(MemoryAllocators.GetSize<T>(count), DefaultAlignment, isForNextFrame: false, callerFile, callerLine).AsSpan<T>();
    }

    public Span<T> AllocateForNextFrame<T>(
        int count,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
        where T : unmanaged
    {
        return Allocate(MemoryAllocators.GetSize<T>(count), DefaultAlignment, isForNextFrame: true, callerFile, callerLine).AsSpan<T>();
    }

    public bool Equals(MemoryFrame other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryFrame other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    internal static MemoryFrame Create(
        int memoryId,
        MemoryBudget budget,
        ReadOnlySpan<char> name)
    {
        var id = MemoryAllocators.Create(memoryId, budget, MemoryAllocatorKind.Frame, name, 0);
        return id == 0 ? default : new MemoryFrame(id);
    }

    internal static void Clear(int stackId)
    {
        if (stackId != 0)
        {
            MemoryStackOperations.Clear(ref MemoryRegistry.GetAllocator(stackId));
        }
    }

    private MemoryBlock Allocate(
        int size,
        int alignment,
        bool isForNextFrame,
        string callerFile,
        int callerLine)
    {
        if (!IsAlive)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("Frame memory was used after its memory was disposed of, or before it was made.");
            }

            return default;
        }

        if (size < 0 || !MemoryAllocators.IsPowerOfTwo(alignment) || alignment > MemoryPages.PageSize)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"Frame memory was asked for {size} bytes aligned to {alignment} at {callerFile}:{callerLine}: sizes can't be negative, and alignments are powers of two up to a page.");
            }

            return default;
        }

        ref var state = ref State;
        ref var instance = ref MemoryRegistry.GetInstance(state.MemoryId);
        ref var thread = ref MemoryThreads.Find(state.MemoryId);
        if (Unsafe.IsNullRef(ref thread))
        {
            Checks.Fail($"Frame memory is for {MemoryInstanceState.MaximumThreadCount} threads at most.");
            return default;
        }

        var frame = Volatile.Read(ref instance.Frame);
        var stackId = isForNextFrame ? ((frame & 1) == 0 ? thread.EvenFrameStackId : thread.OddFrameStackId) : thread.SingleFrameStackId;
        if (stackId == 0)
        {
            MemoryManager.FromId(state.MemoryId).AddFrameStacks(ref thread);
            stackId = isForNextFrame ? ((frame & 1) == 0 ? thread.EvenFrameStackId : thread.OddFrameStackId) : thread.SingleFrameStackId;
        }

        ref var stack = ref MemoryRegistry.GetAllocator(stackId);
        var address = stackId == 0 ? null : MemoryStackOperations.Allocate(ref stack, (nuint)size, (nuint)alignment, isUpper: false);
        if (address == null)
        {
            Checks.Fail($"Frame memory on this thread ran out: {size} more bytes were asked for at {callerFile}:{callerLine}.");
            return default;
        }

        NativeMemory.Clear(address, (nuint)size);
        MemoryAllocators.Record(ref state, _id, MemoryEventKind.Allocate, size, MemoryAllocators.GetCallSite(ref state, callerFile, callerLine));
        return new MemoryBlock(address, size, stackId, frame + (isForNextFrame ? 2 : 1));
    }
}
