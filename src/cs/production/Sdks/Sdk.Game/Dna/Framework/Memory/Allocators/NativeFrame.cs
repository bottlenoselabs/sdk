// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

[PublicAPI]
public readonly unsafe struct NativeFrame : IEquatable<NativeFrame>
{
    public const int DefaultAlignment = 16;

    private readonly int _id;
    private readonly int _generation;

    internal NativeFrame(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistry.GetAllocator(id).Generation;
    }

    public bool IsAlive => MemoryRegistry.IsAllocatorAlive(_id, _generation);

    public Name Name => IsAlive ? State.Name : default;

    public long FrameNumber => IsAlive ? Volatile.Read(ref MemoryRegistry.GetInstance(State.MemoryId).Frame) : 0;

    internal int Id => _id;

    private ref NativeAllocatorState State => ref MemoryRegistry.GetAllocator(_id);

    public static bool operator ==(NativeFrame left, NativeFrame right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(NativeFrame left, NativeFrame right)
    {
        return !left.Equals(right);
    }

    public NativeBlock Allocate(
        int size,
        int alignment = DefaultAlignment,
        MemoryCallSite callSite = default)
    {
        return Allocate(size, alignment, isForNextFrame: false, callSite);
    }

    public NativeBlock AllocateForNextFrame(
        int size,
        int alignment = DefaultAlignment,
        MemoryCallSite callSite = default)
    {
        return Allocate(size, alignment, isForNextFrame: true, callSite);
    }

    public Span<T> Allocate<T>(
        int count,
        MemoryCallSite callSite = default)
        where T : unmanaged
    {
        return Allocate(NativeAllocators.GetSize<T>(count), DefaultAlignment, isForNextFrame: false, callSite).AsSpan<T>();
    }

    public Span<T> AllocateForNextFrame<T>(
        int count,
        MemoryCallSite callSite = default)
        where T : unmanaged
    {
        return Allocate(NativeAllocators.GetSize<T>(count), DefaultAlignment, isForNextFrame: true, callSite).AsSpan<T>();
    }

    public bool Equals(NativeFrame other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is NativeFrame other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    internal static NativeFrame Create(
        int memoryId,
        MemoryBudget budget,
        Name name)
    {
        var id = NativeAllocators.Create(memoryId, budget, NativeAllocatorKind.Frame, name, 0);
        return id == 0 ? default : new NativeFrame(id);
    }

    internal static void Clear(int stackId)
    {
        if (stackId != 0)
        {
            NativeStackOperations.Clear(ref MemoryRegistry.GetAllocator(stackId));
        }
    }

    private NativeBlock Allocate(
        int size,
        int alignment,
        bool isForNextFrame,
        MemoryCallSite callSite)
    {
        if (!IsAlive)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("Frame memory was used after its memory was disposed of, or before it was made."u8);
            }

            return default;
        }

        if (size < 0 || !NativeAllocators.IsPowerOfTwo(alignment) || alignment > MemoryPages.PageSize)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("Frame memory was asked for {0} bytes aligned to {1} at {2}: sizes can't be negative, and alignments are powers of two up to a page."u8, size, alignment, callSite);
            }

            return default;
        }

        ref var state = ref State;
        ref var instance = ref MemoryRegistry.GetInstance(state.MemoryId);
        ref var thread = ref NativeThreads.Find(state.MemoryId);
        if (Unsafe.IsNullRef(ref thread))
        {
            Checks.Fail("Frame memory is for {0} threads at most."u8, MemoryInstanceState.MaximumThreadCount);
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
        var address = stackId == 0 ? null : NativeStackOperations.Allocate(ref stack, (nuint)size, (nuint)alignment, isUpper: false);
        if (address == null)
        {
            Checks.Fail("Frame memory on this thread ran out: {0} more bytes were asked for at {1}."u8, size, callSite);
            return default;
        }

        NativeMemory.Clear(address, (nuint)size);
        NativeAllocators.Record(ref state, _id, MemoryEventKind.Allocate, size, callSite.Id);
        return new NativeBlock(address, size, stackId, frame + (isForNextFrame ? 2 : 1));
    }
}
