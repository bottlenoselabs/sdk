// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static unsafe class MemoryPoolOperations
{
    private const int MinimumBlocksPerSpan = 16;
    private const nuint MinimumSpanSize = 64 * 1024;

    public static void Initialize(
        MemoryAllocatorState* state,
        int blockSize,
        int alignment)
    {
        var size = MemoryAllocators.AlignUp((nuint)Math.Max(blockSize, sizeof(nint)), (nuint)alignment);
        state->BlockSize = (int)size;
        state->Alignment = alignment;
        state->SpanSize = MemoryPages.RoundUp(Math.Max(MinimumSpanSize, (size * MinimumBlocksPerSpan) + (nuint)alignment + (nuint)sizeof(SpanHeader)));
    }

    public static byte* Allocate(MemoryAllocatorState* state)
    {
        state->Lock.Enter();
        byte* block;
        if (state->FreeList != null)
        {
            block = state->FreeList;
            state->FreeList = *(byte**)block;
        }
        else
        {
            if (state->Next == null || state->Next + state->BlockSize > state->End)
            {
                if (!Grow(state))
                {
                    state->Lock.Exit();
                    return null;
                }
            }

            block = state->Next;
            state->Next += state->BlockSize;
        }

        state->Lock.Exit();
        MemoryAllocators.AddAllocated(state, state->BlockSize);
        return block;
    }

    public static void Free(MemoryAllocatorState* state, byte* block)
    {
        if (Checks.IsEnabled)
        {
            NativeMemory.Fill(block, (nuint)state->BlockSize, MemoryAllocators.FreedPattern);
        }

        state->Lock.Enter();
        *(byte**)block = state->FreeList;
        state->FreeList = block;
        state->Lock.Exit();
        MemoryAllocators.AddFreed(state, state->BlockSize);
    }

    public static void Destroy(MemoryAllocatorState* state)
    {
        var budget = MemoryAllocators.GetBudget(state);
        var span = state->Start;
        while (span != null)
        {
            var header = (SpanHeader*)span;
            var next = header->Next;
            var size = header->Size;
            if (budget.IsAlive)
            {
                budget.Decommit(span, size);
                budget.ReturnSpan(span, size);
            }

            span = next;
        }

        state->Start = null;
    }

    private static bool Grow(MemoryAllocatorState* state)
    {
        var budget = MemoryAllocators.GetBudget(state);
        var size = state->SpanSize;
        var span = budget.TakeSpan(size);
        if (span == null || !budget.Commit(span, size))
        {
            return false;
        }

        var header = (SpanHeader*)span;
        header->Next = state->Start;
        header->Size = size;
        state->Start = span;
        state->Next = MemoryAllocators.AlignUp(span + sizeof(SpanHeader), (nuint)state->Alignment);
        state->End = span + size;
        _ = Interlocked.Add(ref state->CommittedBytes, (long)size);
        return true;
    }

    private struct SpanHeader
    {
        public byte* Next;
        public nuint Size;
    }
}
