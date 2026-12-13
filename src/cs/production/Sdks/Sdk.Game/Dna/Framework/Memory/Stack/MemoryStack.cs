// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

[PublicAPI]
public readonly unsafe struct MemoryStack : IEquatable<MemoryStack>, IDisposable
{
    public const int DefaultAlignment = 16;

    private readonly int _id;
    private readonly int _generation;

    internal MemoryStack(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistryFunctions.GetAllocator(id).Generation;
    }

    public bool IsAlive => MemoryRegistryFunctions.IsAllocatorAlive(_id, _generation);

    public StringName Name => IsAlive ? State.Name : default;

    public long Capacity => IsAlive ? (long)State.Capacity : 0;

    public long Used => IsAlive ? (long)(State.Lower + State.Upper) : 0;

    public MemoryStackMark Mark => new(_id, (long)State.Lower, isUpper: false);

    public MemoryStackMark UpperMark => new(_id, (long)State.Upper, isUpper: true);

    internal int Id => _id;

    private ref MemoryAllocatorState State => ref MemoryRegistryFunctions.GetAllocator(_id);

    public static bool operator ==(MemoryStack left, MemoryStack right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryStack left, MemoryStack right)
    {
        return !left.Equals(right);
    }

    public MemoryBlock Allocate(
        int size,
        int alignment = DefaultAlignment,
        MemoryCallSite callSite = default)
    {
        return Allocate(size, alignment, isUpper: false, callSite);
    }

    public MemoryBlock AllocateUpper(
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
        return Allocate(MemoryAllocatorFunctions.GetSize<T>(count), DefaultAlignment, isUpper: false, callSite).AsSpan<T>();
    }

    public Span<T> AllocateUpper<T>(
        int count,
        MemoryCallSite callSite = default)
        where T : unmanaged
    {
        return Allocate(MemoryAllocatorFunctions.GetSize<T>(count), DefaultAlignment, isUpper: true, callSite).AsSpan<T>();
    }

    public void FreeToMark(MemoryStackMark mark)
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

        MemoryStackFunctions.FreeTo(ref State, (nuint)mark.Offset, mark.IsUpper);
        MemoryAllocatorFunctions.Record(ref State, _id, MemoryEventKind.Reset, mark.Offset, 0);
    }

    public void Clear()
    {
        if (!CheckAlive())
        {
            return;
        }

        MemoryStackFunctions.Clear(ref State);
        MemoryAllocatorFunctions.Record(ref State, _id, MemoryEventKind.Reset, 0, 0);
    }

    public void Dispose()
    {
        if (!IsAlive)
        {
            return;
        }

        MemoryAllocatorFunctions.Destroy(_id);
    }

    public bool Equals(MemoryStack other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryStack other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    internal static MemoryStack Create(
        MemoryAllocator source,
        StringName name,
        long capacity,
        int parentId)
    {
        if (capacity is < 0 or > int.MaxValue)
        {
            Checks.Fail("The stack '{0}' was asked for a capacity of {1} bytes."u8, name, capacity);
            return default;
        }

        var id = MemoryAllocatorFunctions.Create(source.Budget, source.Id, name, parentId);
        if (id == 0)
        {
            return default;
        }

        if (!MemoryStackFunctions.Initialize(ref MemoryRegistryFunctions.GetAllocator(id), (nuint)capacity))
        {
            MemoryRegistryFunctions.RemoveAllocator(id);
            Checks.Fail("The stack '{0}' couldn't get {1} bytes from the allocator '{2}'."u8, name, capacity, source.Name);
            return default;
        }

        return new MemoryStack(id);
    }

    private MemoryBlock Allocate(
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
        var address = MemoryStackFunctions.Allocate(ref state, (nuint)size, (nuint)alignment, isUpper);
        if (address == null)
        {
            Checks.Fail("The stack '{0}' has {1} bytes left of {2}, and {3} more were asked for at {4}."u8, state.Name, (long)(state.Capacity - state.Lower - state.Upper), (long)state.Capacity, size, callSite);
            return default;
        }

        NativeMemory.Clear(address, (nuint)size);
        MemoryAllocatorFunctions.Record(ref state, _id, MemoryEventKind.Allocate, size, callSite.Id);
        return new MemoryBlock(address, size, _id, 0);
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
        if (MemoryAllocatorFunctions.IsValidRequest(size, alignment))
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail("A memory stack was asked for {0} bytes aligned to {1}: sizes can't be negative, and alignments are powers of two up to {2}."u8, size, alignment, MemoryAllocatorFunctions.MaximumAlignment);
        }

        return false;
    }
}
