// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

[PublicAPI]
public readonly unsafe struct NativeAllocator : IEquatable<NativeAllocator>
{
    public const int DefaultAlignment = 16;

    private readonly int _id;
    private readonly int _generation;

    private NativeAllocator(int id, int generation)
    {
        _id = id;
        _generation = generation;
    }

    public bool IsAlive => MemoryRegistry.IsAllocatorAlive(_id, _generation);

    public NativeAllocatorKind Kind => IsAlive ? State.Kind : NativeAllocatorKind.None;

    public Name Name => IsAlive ? State.Name : default;

    private ref NativeAllocatorState State => ref MemoryRegistry.GetAllocator(_id);

    public static implicit operator NativeAllocator(NativeStack stack)
    {
        return FromNativeStack(stack);
    }

    public static implicit operator NativeAllocator(NativePool pool)
    {
        return FromNativePool(pool);
    }

    public static implicit operator NativeAllocator(NativeHeap heap)
    {
        return FromNativeHeap(heap);
    }

    public static implicit operator NativeAllocator(NativeFrame frame)
    {
        return FromNativeFrame(frame);
    }

    public static bool operator ==(NativeAllocator left, NativeAllocator right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(NativeAllocator left, NativeAllocator right)
    {
        return !left.Equals(right);
    }

    public static NativeAllocator FromNativeStack(NativeStack stack)
    {
        return From(stack.Id);
    }

    public static NativeAllocator FromNativePool(NativePool pool)
    {
        return From(pool.Id);
    }

    public static NativeAllocator FromNativeHeap(NativeHeap heap)
    {
        return From(heap.Id);
    }

    public static NativeAllocator FromNativeFrame(NativeFrame frame)
    {
        return From(frame.Id);
    }

    public NativeBlock Allocate(
        int size,
        int alignment = DefaultAlignment,
        MemoryCallSite callSite = default)
    {
        switch (Kind)
        {
            case NativeAllocatorKind.Stack:
                return new NativeStack(_id).Allocate(size, alignment, callSite);
            case NativeAllocatorKind.Heap:
                return new NativeHeap(_id).Allocate(size, alignment, callSite);
            case NativeAllocatorKind.Frame:
                return new NativeFrame(_id).Allocate(size, alignment, callSite);
            case NativeAllocatorKind.Pool when size <= State.BlockSize && alignment <= State.Alignment:
                return new NativePool(_id).Allocate(callSite);
            case NativeAllocatorKind.Pool:
                Checks.Fail("The pool '{0}' lends blocks of {1} bytes aligned to {2}, and {3} bytes aligned to {4} were asked for at {5}."u8, State.Name, State.BlockSize, State.Alignment, size, alignment, callSite);
                return default;
            default:
                Checks.Fail("A memory allocator was used after it was disposed of, or before it was made."u8);
                return default;
        }
    }

    public void Free(
        in NativeBlock block,
        MemoryCallSite callSite = default)
    {
        if (block.IsEmpty)
        {
            return;
        }

        switch (Kind)
        {
            case NativeAllocatorKind.Stack:
                FreeFromStack(block);
                break;
            case NativeAllocatorKind.Pool:
                new NativePool(_id).Free(block, callSite);
                break;
            case NativeAllocatorKind.Heap:
                new NativeHeap(_id).Free(block, callSite);
                break;
            case NativeAllocatorKind.Frame:
                break;
            default:
                Checks.Fail("A memory allocator was used after it was disposed of, or before it was made."u8);
                break;
        }
    }

    public bool Equals(NativeAllocator other)
    {
        return _id == other._id && _generation == other._generation;
    }

    public override bool Equals(object? obj)
    {
        return obj is NativeAllocator other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_id, _generation);
    }

    private static NativeAllocator From(int id)
    {
        return id == 0 ? default : new NativeAllocator(id, MemoryRegistry.GetAllocator(id).Generation);
    }

    private void FreeFromStack(in NativeBlock block)
    {
        ref var state = ref State;
        var end = (nuint)(block.Address - state.Start) + (nuint)block.Length;
        if (end == state.Lower)
        {
            NativeStackOperations.FreeTo(ref state, (nuint)(block.Address - state.Start), isUpper: false);
        }
    }
}
