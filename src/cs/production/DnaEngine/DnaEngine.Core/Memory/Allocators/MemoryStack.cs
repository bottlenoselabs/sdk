// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Memory.Allocators;

[PublicAPI]
public readonly unsafe struct MemoryStack : IEquatable<MemoryStack>, IDisposable
{
    public const int DefaultAlignment = 16;

    private readonly int _id;
    private readonly int _generation;

    internal MemoryStack(int id)
    {
        _id = id;
        _generation = id == 0 ? 0 : MemoryRegistry.GetAllocator(id).Generation;
    }

    public bool IsAlive => MemoryRegistry.IsAllocatorAlive(_id, _generation);

    public Name Name => IsAlive ? State.Name : default;

    public long Capacity => IsAlive ? (long)State.Capacity : 0;

    public long Used => IsAlive ? (long)(State.Lower + State.Upper) : 0;

    public MemoryStackMark Mark => new(_id, (long)State.Lower, IsUpper: false);

    public MemoryStackMark UpperMark => new(_id, (long)State.Upper, IsUpper: true);

    internal int Id => _id;

    private ref MemoryAllocatorState State => ref MemoryRegistry.GetAllocator(_id);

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
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        return Allocate(size, alignment, isUpper: false, callerFile, callerLine);
    }

    public MemoryBlock AllocateUpper(
        int size,
        int alignment = DefaultAlignment,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        return Allocate(size, alignment, isUpper: true, callerFile, callerLine);
    }

    public Span<T> Allocate<T>(
        int count,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
        where T : unmanaged
    {
        return Allocate(MemoryAllocators.GetSize<T>(count), DefaultAlignment, isUpper: false, callerFile, callerLine).AsSpan<T>();
    }

    public Span<T> AllocateUpper<T>(
        int count,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
        where T : unmanaged
    {
        return Allocate(MemoryAllocators.GetSize<T>(count), DefaultAlignment, isUpper: true, callerFile, callerLine).AsSpan<T>();
    }

    public void FreeToMark(MemoryStackMark mark)
    {
        if (!CheckAlive())
        {
            return;
        }

        if (Checks.IsEnabled && mark.AllocatorId != _id)
        {
            Checks.Fail($"A mark of another allocator was given to the stack '{State.Name}'.");
            return;
        }

        MemoryStackOperations.FreeTo(ref State, (nuint)mark.Offset, mark.IsUpper);
        MemoryAllocators.Record(ref State, _id, MemoryEventKind.Reset, mark.Offset, 0);
    }

    public void Clear()
    {
        if (!CheckAlive())
        {
            return;
        }

        MemoryStackOperations.Clear(ref State);
        MemoryAllocators.Record(ref State, _id, MemoryEventKind.Reset, 0, 0);
    }

    public void Dispose()
    {
        if (!IsAlive)
        {
            return;
        }

        MemoryStackOperations.Destroy(ref State);
        MemoryRegistry.RemoveAllocator(_id);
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
        int memoryId,
        MemoryBudget budget,
        ReadOnlySpan<char> name,
        long capacity,
        int parentId)
    {
        var id = MemoryAllocators.Create(memoryId, budget, MemoryAllocatorKind.Stack, name, parentId);
        if (id == 0)
        {
            return default;
        }

        if (!MemoryStackOperations.Initialize(ref MemoryRegistry.GetAllocator(id), capacity))
        {
            MemoryRegistry.RemoveAllocator(id);
            Checks.Fail($"The stack '{name}' couldn't reserve {capacity} bytes of address space.");
            return default;
        }

        return new MemoryStack(id);
    }

    private MemoryBlock Allocate(
        int size,
        int alignment,
        bool isUpper,
        string callerFile,
        int callerLine)
    {
        if (!CheckAlive() || !CheckSize(size, alignment))
        {
            return default;
        }

        ref var state = ref State;
        var address = MemoryStackOperations.Allocate(ref state, (nuint)size, (nuint)alignment, isUpper);
        if (address == null)
        {
            Checks.Fail($"The stack '{state.Name}' has {(long)(state.Capacity - state.Lower - state.Upper)} bytes left of {(long)state.Capacity}, and {size} more were asked for at {callerFile}:{callerLine}.");
            return default;
        }

        NativeMemory.Clear(address, (nuint)size);
        MemoryAllocators.Record(ref state, _id, MemoryEventKind.Allocate, size, MemoryAllocators.GetCallSite(ref state, callerFile, callerLine));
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
            Checks.Fail("A memory stack was used after it was disposed of, or before it was made.");
        }

        return false;
    }

    private static bool CheckSize(int size, int alignment)
    {
        if (size >= 0 && MemoryAllocators.IsPowerOfTwo(alignment) && alignment <= MemoryPages.PageSize)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail($"A memory stack was asked for {size} bytes aligned to {alignment}: sizes can't be negative, and alignments are powers of two up to a page.");
        }

        return false;
    }
}
