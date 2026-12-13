// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

[PublicAPI]
public readonly unsafe struct MemoryFrame : IEquatable<MemoryFrame>
{
    public const int DefaultAlignment = 16;

    private readonly int _id;
    private readonly int _generation;

    internal MemoryFrame(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistryFunctions.GetAllocator(id).Generation;
    }

    public bool IsAlive => MemoryRegistryFunctions.IsAllocatorAlive(_id, _generation);

    public StringName Name => IsAlive ? State.Name : default;

    public long FrameNumber => IsAlive ? Volatile.Read(ref MemoryRegistryFunctions.GetState().Frame) : 0;

    internal int Id => _id;

    private ref MemoryAllocatorState State => ref MemoryRegistryFunctions.GetAllocator(_id);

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
        MemoryCallSite callSite = default)
    {
        return Allocate(size, alignment, isForNextFrame: false, callSite);
    }

    public MemoryBlock AllocateForNextFrame(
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
        return Allocate(MemoryAllocatorFunctions.GetSize<T>(count), DefaultAlignment, isForNextFrame: false, callSite).AsSpan<T>();
    }

    public Span<T> AllocateForNextFrame<T>(
        int count,
        MemoryCallSite callSite = default)
        where T : unmanaged
    {
        return Allocate(MemoryAllocatorFunctions.GetSize<T>(count), DefaultAlignment, isForNextFrame: true, callSite).AsSpan<T>();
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
        MemoryAllocator source,
        StringName name)
    {
        var id = MemoryAllocatorFunctions.Create(source.Budget, source.Id, name, 0);
        return id == 0 ? default : new MemoryFrame(id);
    }

    internal static void Clear(int stackId)
    {
        if (stackId != 0)
        {
            MemoryStackFunctions.Clear(ref MemoryRegistryFunctions.GetAllocator(stackId));
        }
    }

    private MemoryBlock Allocate(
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

        if (!MemoryAllocatorFunctions.IsValidRequest(size, alignment))
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("Frame memory was asked for {0} bytes aligned to {1} at {2}: sizes can't be negative, and alignments are powers of two up to {3}."u8, size, alignment, callSite, MemoryAllocatorFunctions.MaximumAlignment);
            }

            return default;
        }

        ref var state = ref State;
        ref var memory = ref MemoryRegistryFunctions.GetState();
        ref var thread = ref MemoryThreadFunctions.Find();
        if (Unsafe.IsNullRef(ref thread))
        {
            Checks.Fail("Frame memory is for {0} threads at most."u8, MemoryState.MaximumThreadCount);
            return default;
        }

        var frame = Volatile.Read(ref memory.Frame);
        var stackId = isForNextFrame ? ((frame & 1) == 0 ? thread.EvenFrameStackId : thread.OddFrameStackId) : thread.SingleFrameStackId;
        if (stackId == 0)
        {
            Memory.AddFrameStacks(ref thread);
            stackId = isForNextFrame ? ((frame & 1) == 0 ? thread.EvenFrameStackId : thread.OddFrameStackId) : thread.SingleFrameStackId;
        }

        ref var stack = ref MemoryRegistryFunctions.GetAllocator(stackId);
        var address = stackId == 0 ? null : MemoryStackFunctions.Allocate(ref stack, (nuint)size, (nuint)alignment, isUpper: false);
        if (address == null)
        {
            Checks.Fail("Frame memory on this thread ran out: {0} more bytes were asked for at {1}."u8, size, callSite);
            return default;
        }

        NativeMemory.Clear(address, (nuint)size);
        MemoryAllocatorFunctions.Record(ref state, _id, MemoryEventKind.Allocate, size, callSite.Id);
        return new MemoryBlock(address, size, stackId, frame + (isForNextFrame ? 2 : 1));
    }
}
