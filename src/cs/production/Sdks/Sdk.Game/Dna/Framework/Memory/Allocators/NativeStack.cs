// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

[PublicAPI]
public readonly unsafe struct NativeStack : IEquatable<NativeStack>, IDisposable
{
    public const int DefaultAlignment = 16;

    private readonly int _id;
    private readonly int _generation;

    internal NativeStack(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistry.GetAllocator(id).Generation;
    }

    public bool IsAlive => MemoryRegistry.IsAllocatorAlive(_id, _generation);

    public Name Name => IsAlive ? State.Name : default;

    public long Capacity => IsAlive ? (long)State.Capacity : 0;

    public long Used => IsAlive ? (long)(State.Lower + State.Upper) : 0;

    public NativeStackMark Mark => new(_id, (long)State.Lower, isUpper: false);

    public NativeStackMark UpperMark => new(_id, (long)State.Upper, isUpper: true);

    internal int Id => _id;

    private ref NativeAllocatorState State => ref MemoryRegistry.GetAllocator(_id);

    public static bool operator ==(NativeStack left, NativeStack right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(NativeStack left, NativeStack right)
    {
        return !left.Equals(right);
    }

    public NativeBlock Allocate(
        int size,
        int alignment = DefaultAlignment,
        MemoryCallSite callSite = default)
    {
        return Allocate(size, alignment, isUpper: false, callSite);
    }

    public NativeBlock AllocateUpper(
        int size,
        int alignment = DefaultAlignment,
        MemoryCallSite callSite = default)
    {
        return Allocate(size, alignment, isUpper: true, callSite);
    }

    public Span<T> Allocate<T>(
        int count,
        MemoryCallSite callSite = default)
        where T : unmanaged
    {
        return Allocate(NativeAllocators.GetSize<T>(count), DefaultAlignment, isUpper: false, callSite).AsSpan<T>();
    }

    public Span<T> AllocateUpper<T>(
        int count,
        MemoryCallSite callSite = default)
        where T : unmanaged
    {
        return Allocate(NativeAllocators.GetSize<T>(count), DefaultAlignment, isUpper: true, callSite).AsSpan<T>();
    }

    public void FreeToMark(NativeStackMark mark)
    {
        if (!CheckAlive())
        {
            return;
        }

        if (Checks.IsEnabled && mark.AllocatorId != _id)
        {
            Checks.Fail("A mark of another allocator was given to the stack '{0}'."u8, State.Name);
            return;
        }

        NativeStackOperations.FreeTo(ref State, (nuint)mark.Offset, mark.IsUpper);
        NativeAllocators.Record(ref State, _id, MemoryEventKind.Reset, mark.Offset, 0);
    }

    public void Clear()
    {
        if (!CheckAlive())
        {
            return;
        }

        NativeStackOperations.Clear(ref State);
        NativeAllocators.Record(ref State, _id, MemoryEventKind.Reset, 0, 0);
    }

    public void Dispose()
    {
        if (!IsAlive)
        {
            return;
        }

        NativeStackOperations.Destroy(ref State);
        MemoryRegistry.RemoveAllocator(_id);
    }

    public bool Equals(NativeStack other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is NativeStack other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    internal static NativeStack Create(
        int memoryId,
        MemoryBudget budget,
        Name name,
        long capacity,
        int parentId)
    {
        var id = NativeAllocators.Create(memoryId, budget, NativeAllocatorKind.Stack, name, parentId);
        if (id == 0)
        {
            return default;
        }

        if (!NativeStackOperations.Initialize(ref MemoryRegistry.GetAllocator(id), capacity))
        {
            MemoryRegistry.RemoveAllocator(id);
            Checks.Fail("The stack '{0}' couldn't reserve {1} bytes of address space."u8, name, capacity);
            return default;
        }

        return new NativeStack(id);
    }

    private NativeBlock Allocate(
        int size,
        int alignment,
        bool isUpper,
        MemoryCallSite callSite)
    {
        if (!CheckAlive() || !CheckSize(size, alignment))
        {
            return default;
        }

        ref var state = ref State;
        var address = NativeStackOperations.Allocate(ref state, (nuint)size, (nuint)alignment, isUpper);
        if (address == null)
        {
            Checks.Fail("The stack '{0}' has {1} bytes left of {2}, and {3} more were asked for at {4}."u8, state.Name, (long)(state.Capacity - state.Lower - state.Upper), (long)state.Capacity, size, callSite);
            return default;
        }

        NativeMemory.Clear(address, (nuint)size);
        NativeAllocators.Record(ref state, _id, MemoryEventKind.Allocate, size, callSite.Id);
        return new NativeBlock(address, size, _id, 0);
    }

    private bool CheckAlive()
    {
        if (IsAlive)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail("A memory stack was used after it was disposed of, or before it was made."u8);
        }

        return false;
    }

    private static bool CheckSize(int size, int alignment)
    {
        if (size >= 0 && NativeAllocators.IsPowerOfTwo(alignment) && alignment <= MemoryPages.PageSize)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail("A memory stack was asked for {0} bytes aligned to {1}: sizes can't be negative, and alignments are powers of two up to a page."u8, size, alignment);
        }

        return false;
    }
}
