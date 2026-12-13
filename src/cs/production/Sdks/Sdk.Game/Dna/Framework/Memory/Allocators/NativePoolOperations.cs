// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

internal static unsafe class NativePoolOperations
{
    private const int MinimumBlocksPerSpan = 16;
    private const nuint MinimumSpanSize = 64 * 1024;

    public static void Initialize(
        ref NativeAllocatorState state,
        int blockSize,
        int alignment)
    {
        var size = NativeAllocators.AlignUp((nuint)Math.Max(blockSize, sizeof(nint)), (nuint)alignment);
        state.BlockSize = (int)size;
        state.Alignment = alignment;
        state.SpanSize = MemoryPages.RoundUp(Math.Max(MinimumSpanSize, (size * MinimumBlocksPerSpan) + (nuint)alignment + (nuint)sizeof(NativePoolSpanHeader)));
    }

    public static byte* Allocate(ref NativeAllocatorState state)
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
        NativeAllocators.AddAllocated(ref state, state.BlockSize);
        return block;
    }

    public static void Free(ref NativeAllocatorState state, byte* block)
    {
        if (Checks.IsEnabled)
        {
            NativeMemory.Fill(block, (nuint)state.BlockSize, NativeAllocators.FreedPattern);
        }

        state.Lock.Enter();
        *(byte**)block = state.FreeList;
        state.FreeList = block;
        state.Lock.Exit();
        NativeAllocators.AddFreed(ref state, state.BlockSize);
    }

    public static void Destroy(ref NativeAllocatorState state)
    {
        var budget = NativeAllocators.GetBudget(ref state);
        var span = state.Start;
        while (span != null)
        {
            var header = (NativePoolSpanHeader*)span;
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

    private static bool Grow(ref NativeAllocatorState state)
    {
        var budget = NativeAllocators.GetBudget(ref state);
        var size = state.SpanSize;
        var span = budget.TakeSpan(size);
        if (span == null || !budget.Commit(span, size))
        {
            return false;
        }

        var header = (NativePoolSpanHeader*)span;
        header->Next = state.Start;
        header->Size = size;
        state.Start = span;
        state.Next = NativeAllocators.AlignUp(span + sizeof(NativePoolSpanHeader), (nuint)state.Alignment);
        state.End = span + size;
        _ = Interlocked.Add(ref state.CommittedBytes, (long)size);
        return true;
    }
}
