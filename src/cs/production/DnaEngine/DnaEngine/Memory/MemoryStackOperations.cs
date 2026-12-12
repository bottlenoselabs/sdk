// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static unsafe class MemoryStackOperations
{
    private const nuint CommitStep = 64 * 1024;

    public static bool Initialize(MemoryAllocatorState* state, long capacity)
    {
        var size = MemoryPages.RoundUp((nuint)Math.Max(capacity, 1));
        var start = MemoryPages.Reserve(size);
        if (start == null)
        {
            return false;
        }

        state->Start = start;
        state->Capacity = size;
        return true;
    }

    public static void Destroy(MemoryAllocatorState* state)
    {
        if (state->Start == null)
        {
            return;
        }

        MemoryAllocators.GetBudget(state).Release(state->Start, state->Capacity, state->CommittedLower + state->CommittedUpper);
        state->Start = null;
    }

    public static byte* Allocate(
        MemoryAllocatorState* state,
        nuint size,
        nuint alignment,
        bool isUpper)
    {
        var address = isUpper ? AllocateUpper(state, size, alignment) : AllocateLower(state, size, alignment);
        if (address != null)
        {
            var used = (long)(state->Lower + state->Upper);
            Volatile.Write(ref state->AllocatedBytes, used);
            Volatile.Write(ref state->PeakBytes, Math.Max(state->PeakBytes, used));
            state->AllocationCount++;
        }

        return address;
    }

    public static void FreeTo(
        MemoryAllocatorState* state,
        nuint offset,
        bool isUpper)
    {
        if (isUpper)
        {
            if (offset < state->Upper)
            {
                Fill(state->Start + state->Capacity - state->Upper, state->Upper - offset);
                state->Upper = offset;
            }
        }
        else if (offset < state->Lower)
        {
            Fill(state->Start + offset, state->Lower - offset);
            state->Lower = offset;
        }

        state->ResetCount++;
        Volatile.Write(ref state->AllocatedBytes, (long)(state->Lower + state->Upper));
    }

    public static void Clear(MemoryAllocatorState* state)
    {
        Fill(state->Start, state->Lower);
        Fill(state->Start + state->Capacity - state->Upper, state->Upper);
        state->Lower = 0;
        state->Upper = 0;
        state->ResetCount++;
        Volatile.Write(ref state->AllocatedBytes, 0);
    }

    private static byte* AllocateLower(
        MemoryAllocatorState* state,
        nuint size,
        nuint alignment)
    {
        var start = MemoryAllocators.AlignUp(state->Lower, alignment);
        var end = start + size;
        if (end < start || end + state->Upper > state->Capacity)
        {
            return null;
        }

        if (end > state->CommittedLower)
        {
            var target = Math.Min(MemoryPages.RoundUp(Math.Max(end, state->CommittedLower + CommitStep)), state->Capacity - state->CommittedUpper);
            if (target > state->CommittedLower)
            {
                if (!MemoryAllocators.GetBudget(state).Commit(state->Start + state->CommittedLower, target - state->CommittedLower))
                {
                    return null;
                }

                Volatile.Write(ref state->CommittedBytes, state->CommittedBytes + (long)(target - state->CommittedLower));
                state->CommittedLower = target;
            }
        }

        state->Lower = end;
        return state->Start + start;
    }

    private static byte* AllocateUpper(
        MemoryAllocatorState* state,
        nuint size,
        nuint alignment)
    {
        var top = state->Capacity - state->Upper;
        if (size > top)
        {
            return null;
        }

        var start = (top - size) & ~(alignment - 1);
        if (start < state->Lower)
        {
            return null;
        }

        var used = state->Capacity - start;
        if (used > state->CommittedUpper)
        {
            var target = Math.Min(MemoryPages.RoundUp(Math.Max(used, state->CommittedUpper + CommitStep)), state->Capacity - state->CommittedLower);
            if (target > state->CommittedUpper)
            {
                if (!MemoryAllocators.GetBudget(state).Commit(state->Start + state->Capacity - target, target - state->CommittedUpper))
                {
                    return null;
                }

                Volatile.Write(ref state->CommittedBytes, state->CommittedBytes + (long)(target - state->CommittedUpper));
                state->CommittedUpper = target;
            }
        }

        state->Upper = used;
        return state->Start + start;
    }

    private static void Fill(byte* start, nuint length)
    {
        if (Checks.IsEnabled && length > 0)
        {
            NativeMemory.Fill(start, length, MemoryAllocators.FreedPattern);
        }
    }
}
