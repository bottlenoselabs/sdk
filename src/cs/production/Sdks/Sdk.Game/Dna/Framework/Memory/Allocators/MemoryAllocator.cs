// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

[PublicAPI]
public readonly unsafe struct MemoryAllocator : IEquatable<MemoryAllocator>
{
    public const int DefaultAlignment = 16;

    private readonly int _id;
    private readonly int _generation;

    private MemoryAllocator(int id, int generation)
    {
        _id = id;
        _generation = generation;
    }

    public bool IsAlive => MemoryRegistry.IsAllocatorAlive(_id, _generation);

    public MemoryAllocatorKind Kind => IsAlive ? State.Kind : MemoryAllocatorKind.None;

    public Name Name => IsAlive ? State.Name : default;

    private ref MemoryAllocatorState State => ref MemoryRegistry.GetAllocator(_id);

    public static implicit operator MemoryAllocator(MemoryStack stack)
    {
        return FromMemoryStack(stack);
    }

    public static implicit operator MemoryAllocator(MemoryPool pool)
    {
        return FromMemoryPool(pool);
    }

    public static implicit operator MemoryAllocator(MemoryHeap heap)
    {
        return FromMemoryHeap(heap);
    }

    public static implicit operator MemoryAllocator(MemoryFrame frame)
    {
        return FromMemoryFrame(frame);
    }

    public static bool operator ==(MemoryAllocator left, MemoryAllocator right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryAllocator left, MemoryAllocator right)
    {
        return !left.Equals(right);
    }

    public static MemoryAllocator FromMemoryStack(MemoryStack stack)
    {
        return From(stack.Id);
    }

    public static MemoryAllocator FromMemoryPool(MemoryPool pool)
    {
        return From(pool.Id);
    }

    public static MemoryAllocator FromMemoryHeap(MemoryHeap heap)
    {
        return From(heap.Id);
    }

    public static MemoryAllocator FromMemoryFrame(MemoryFrame frame)
    {
        return From(frame.Id);
    }

    public MemoryBlock Allocate(
        int size,
        int alignment = DefaultAlignment,
        MemoryCallSite callSite = default)
    {
        switch (Kind)
        {
            case MemoryAllocatorKind.Stack:
                return new MemoryStack(_id).Allocate(size, alignment, callSite);
            case MemoryAllocatorKind.Heap:
                return new MemoryHeap(_id).Allocate(size, alignment, callSite);
            case MemoryAllocatorKind.Frame:
                return new MemoryFrame(_id).Allocate(size, alignment, callSite);
            case MemoryAllocatorKind.Pool when size <= State.BlockSize && alignment <= State.Alignment:
                return new MemoryPool(_id).Allocate(callSite);
            case MemoryAllocatorKind.Pool:
                Checks.Fail("The pool '{0}' lends blocks of {1} bytes aligned to {2}, and {3} bytes aligned to {4} were asked for at {5}."u8, State.Name, State.BlockSize, State.Alignment, size, alignment, callSite);
                return default;
            default:
                Checks.Fail("A memory allocator was used after it was disposed of, or before it was made."u8);
                return default;
        }
    }

    public void Free(
        in MemoryBlock block,
        MemoryCallSite callSite = default)
    {
        if (block.IsEmpty)
        {
            return;
        }

        switch (Kind)
        {
            case MemoryAllocatorKind.Stack:
                FreeFromStack(block);
                break;
            case MemoryAllocatorKind.Pool:
                new MemoryPool(_id).Free(block, callSite);
                break;
            case MemoryAllocatorKind.Heap:
                new MemoryHeap(_id).Free(block, callSite);
                break;
            case MemoryAllocatorKind.Frame:
                break;
            default:
                Checks.Fail("A memory allocator was used after it was disposed of, or before it was made."u8);
                break;
        }
    }

    public bool Equals(MemoryAllocator other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryAllocator other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    private static MemoryAllocator From(int id)
    {
        return id == 0 ? default : new MemoryAllocator(id, MemoryRegistry.GetAllocator(id).Generation);
    }

    private void FreeFromStack(in MemoryBlock block)
    {
        ref var state = ref State;
        var end = (nuint)(block.Address - state.Start) + (nuint)block.Length;
        if (end == state.Lower)
        {
            MemoryStackOperations.FreeTo(ref state, (nuint)(block.Address - state.Start), isUpper: false);
        }
    }
}
