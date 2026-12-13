// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

internal static unsafe class MemoryPoolOperations
{
    private const int MinimumBlocksPerSpan = 16;
    private const nuint MinimumSpanSize = 64 * 1024;

    public static void Initialize(
        ref MemoryAllocatorState state,
        int blockSize,
        int alignment)
    {
        var size = MemoryAllocators.AlignUp((nuint)Math.Max(blockSize, sizeof(nint)), (nuint)alignment);
        state.BlockSize = (int)size;
        state.Alignment = alignment;
        state.SpanSize = MemoryPages.RoundUp(Math.Max(MinimumSpanSize, (size * MinimumBlocksPerSpan) + (nuint)alignment + (nuint)sizeof(MemoryPoolSpanHeader)));
    }

    public static byte* Allocate(ref MemoryAllocatorState state)
    {
        state.Lock.Enter();
        byte* block;
        if (state.FreeList != null)
        {
            block = state.FreeList;
            state.FreeList = *(byte**)block;
        }
        else
        {
            if (state.Next == null || state.Next + state.BlockSize > state.End)
            {
                if (!Grow(ref state))
                {
                    state.Lock.Exit();
                    return null;
                }
            }

            block = state.Next;
            state.Next += state.BlockSize;
        }

        state.Lock.Exit();
        MemoryAllocators.AddAllocated(ref state, state.BlockSize);
        return block;
    }

    public static void Free(ref MemoryAllocatorState state, byte* block)
    {
        if (Checks.IsEnabled)
        {
            NativeMemory.Fill(block, (nuint)state.BlockSize, MemoryAllocators.FreedPattern);
        }

        state.Lock.Enter();
        *(byte**)block = state.FreeList;
        state.FreeList = block;
        state.Lock.Exit();
        MemoryAllocators.AddFreed(ref state, state.BlockSize);
    }

    public static void Destroy(ref MemoryAllocatorState state)
    {
        var budget = MemoryAllocators.GetBudget(ref state);
        var span = state.Start;
        while (span != null)
        {
            var header = (MemoryPoolSpanHeader*)span;
            var next = header->Next;
            var size = header->Size;
            if (budget.IsAlive)
            {
                budget.Decommit(span, size);
                budget.ReturnSpan(span, size);
            }

            span = next;
        }

        state.Start = null;
    }

    private static bool Grow(ref MemoryAllocatorState state)
    {
        var budget = MemoryAllocators.GetBudget(ref state);
        var size = state.SpanSize;
        var span = budget.TakeSpan(size);
        if (span == null || !budget.Commit(span, size))
        {
            return false;
        }

        var header = (MemoryPoolSpanHeader*)span;
        header->Next = state.Start;
        header->Size = size;
        state.Start = span;
        state.Next = MemoryAllocators.AlignUp(span + sizeof(MemoryPoolSpanHeader), (nuint)state.Alignment);
        state.End = span + size;
        _ = Interlocked.Add(ref state.CommittedBytes, (long)size);
        return true;
    }
}
