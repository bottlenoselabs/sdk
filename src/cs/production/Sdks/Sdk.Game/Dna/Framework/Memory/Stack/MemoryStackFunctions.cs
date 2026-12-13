// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

internal static unsafe class MemoryStackFunctions
{
    public static bool Initialize(ref MemoryAllocatorState state, nuint capacity)
    {
        var start = MemoryAllocatorFunctions.AllocateFrom(state.SourceId, capacity, (nuint)MemoryAllocatorFunctions.MaximumAlignment, 0);
        if (start == null)
        {
            return false;
        }

        state.Start = start;
        state.Capacity = capacity;
        state.CapacityBytes = (long)capacity;
        return true;
    }

    public static byte* Allocate(
        ref MemoryAllocatorState state,
        nuint size,
        nuint alignment,
        bool isUpper)
    {
        var address = isUpper ? AllocateUpper(ref state, size, alignment) : AllocateLower(ref state, size, alignment);
        if (address != null)
        {
            var used = (long)(state.Lower + state.Upper);
            Volatile.Write(ref state.AllocatedBytes, used);
            Volatile.Write(ref state.PeakBytes, Math.Max(state.PeakBytes, used));
            state.AllocationCount++;
        }

        return address;
    }

    public static void FreeTo(
        ref MemoryAllocatorState state,
        nuint offset,
        bool isUpper)
    {
        if (isUpper)
        {
            if (offset < state.Upper)
            {
                Fill(state.Start + state.Capacity - state.Upper, state.Upper - offset);
                state.Upper = offset;
            }
        }
        else if (offset < state.Lower)
        {
            Fill(state.Start + offset, state.Lower - offset);
            state.Lower = offset;
        }

        state.ResetCount++;
        Volatile.Write(ref state.AllocatedBytes, (long)(state.Lower + state.Upper));
    }

    public static void Clear(ref MemoryAllocatorState state)
    {
        Fill(state.Start, state.Lower);
        Fill(state.Start + state.Capacity - state.Upper, state.Upper);
        state.Lower = 0;
        state.Upper = 0;
        state.ResetCount++;
        Volatile.Write(ref state.AllocatedBytes, 0);
    }

    private static byte* AllocateLower(
        ref MemoryAllocatorState state,
        nuint size,
        nuint alignment)
    {
        var start = MemoryAllocatorFunctions.AlignUp(state.Lower, alignment);
        var end = start + size;
        if (end < start || end + state.Upper > state.Capacity)
        {
            return null;
        }

        state.Lower = end;
        return state.Start + start;
    }

    private static byte* AllocateUpper(
        ref MemoryAllocatorState state,
        nuint size,
        nuint alignment)
    {
        var top = state.Capacity - state.Upper;
        if (size > top)
        {
            return null;
        }

        var start = (top - size) & ~(alignment - 1);
        if (start < state.Lower)
        {
            return null;
        }

        state.Upper = state.Capacity - start;
        return state.Start + start;
    }

    private static void Fill(byte* start, nuint length)
    {
        if (Checks.IsEnabled && length > 0)
        {
            NativeMemory.Fill(start, length, MemoryAllocatorFunctions.FreedPattern);
        }
    }
}
