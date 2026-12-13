// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

internal static unsafe class MemoryAllocators
{
    public const byte FreedPattern = 0xDD;

    private const int LeakTextLength = 2048;

    public static int Create(
        int memoryId,
        MemoryBudget budget,
        MemoryAllocatorKind kind,
        Name name,
        int parentId)
    {
        var id = MemoryRegistry.AddAllocator();
        if (id == 0)
        {
            Checks.Fail("The engine has {0} memory allocators at most, and making '{1}' would be one more."u8, MemoryRegistry.MaximumAllocatorCount, name);
            return 0;
        }

        ref var state = ref MemoryRegistry.GetAllocator(id);
        state.Kind = kind;
        state.MemoryId = memoryId;
        state.BudgetId = budget.Id;
        state.ParentId = parentId;
        state.Name = name;
        return id;
    }

    public static MemoryBudget GetBudget(ref MemoryAllocatorState state)
    {
        return new MemoryBudget(state.BudgetId);
    }

    public static void AddAllocated(ref MemoryAllocatorState state, long size)
    {
        var allocated = Interlocked.Add(ref state.AllocatedBytes, size);
        _ = Interlocked.Increment(ref state.AllocationCount);
        _ = Interlocked.Increment(ref state.LiveCount);
        var peak = Volatile.Read(ref state.PeakBytes);
        while (allocated > peak)
        {
            var seen = Interlocked.CompareExchange(ref state.PeakBytes, allocated, peak);
            if (seen == peak)
            {
                break;
            }

            peak = seen;
        }
    }

    public static void AddFreed(ref MemoryAllocatorState state, long size)
    {
        _ = Interlocked.Add(ref state.AllocatedBytes, -size);
        _ = Interlocked.Increment(ref state.FreeCount);
        _ = Interlocked.Decrement(ref state.LiveCount);
    }

    public static void Record(
        ref MemoryAllocatorState state,
        int allocatorId,
        MemoryEventKind kind,
        long size,
        int callSite)
    {
        ref var instance = ref MemoryRegistry.GetInstance(state.MemoryId);
        if (instance.IsRecordingEvents == 0)
        {
            return;
        }

        ref var thread = ref MemoryThreads.Find(state.MemoryId);
        if (Unsafe.IsNullRef(ref thread) || thread.Events == 0)
        {
            return;
        }

        var count = thread.EventCount;
        ((MemoryEvent*)thread.Events)[count % instance.EventCapacity] = new MemoryEvent(
            Stopwatch.GetTimestamp(),
            Volatile.Read(ref instance.Frame),
            size,
            allocatorId,
            callSite,
            thread.Index,
            kind);
        Volatile.Write(ref thread.EventCount, count + 1);
    }

    public static void Track(
        int allocatorId,
        byte* address,
        int callSite)
    {
        MemoryRegistry.Track(allocatorId, address, callSite);
    }

    public static bool Untrack(int allocatorId, byte* address)
    {
        return MemoryRegistry.Untrack(allocatorId, address);
    }

    public static void ReportLeaks(int allocatorId, ReadOnlySpan<int> childIds = default)
    {
        if (!Checks.IsEnabled)
        {
            return;
        }

        using var callSites = MemoryCallSiteCounts.Create();
        var count = MemoryRegistry.CountLiveBlocks(allocatorId, callSites);
        foreach (var childId in childIds)
        {
            count += MemoryRegistry.CountLiveBlocks(childId, callSites);
        }

        if (count == 0)
        {
            return;
        }

        Span<byte> text = stackalloc byte[LeakTextLength];
        var length = 0;
        var isWhole = true;
        for (var blockCount = callSites.TakeLargest(out var callSite); blockCount > 0 && isWhole; blockCount = callSites.TakeLargest(out callSite))
        {
            length += MemoryUtf8.Format(
                text[length..],
                "\n  {0} from {1}"u8,
                2,
                blockCount,
                new MemoryCallSite(callSite),
                default(MemoryUtf8NoValue),
                default(MemoryUtf8NoValue),
                out isWhole);
        }

        ref var state = ref MemoryRegistry.GetAllocator(allocatorId);
        Checks.Fail("The allocator '{0}' was disposed of with {1} blocks that were never given back:{2}"u8, state.Name, count, new MemoryUtf8Text(text[..length]));
    }

    public static int GetSize<T>(int count)
        where T : unmanaged
    {
        var size = (long)count * sizeof(T);
        return size is < 0 or > int.MaxValue ? -1 : (int)size;
    }

    public static nuint AlignUp(nuint value, nuint alignment)
    {
        return (value + alignment - 1) & ~(alignment - 1);
    }

    public static byte* AlignUp(byte* address, nuint alignment)
    {
        return (byte*)AlignUp((nuint)address, alignment);
    }

    public static bool IsPowerOfTwo(int value)
    {
        return value > 0 && (value & (value - 1)) == 0;
    }
}
