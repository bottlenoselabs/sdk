// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.DnaEngine.Memory.Allocators;

internal static unsafe class MemoryAllocators
{
    public const byte FreedPattern = 0xDD;

    public static int Create(
        int memoryId,
        MemoryBudget budget,
        MemoryAllocatorKind kind,
        ReadOnlySpan<char> name,
        int parentId)
    {
        var id = MemoryRegistry.AddAllocator();
        if (id == 0)
        {
            Checks.Fail($"The engine has {MemoryRegistry.MaximumAllocatorCount} memory allocators at most, and making '{name}' would be one more.");
            return 0;
        }

        ref var state = ref MemoryRegistry.GetAllocator(id);
        state.Kind = kind;
        state.MemoryId = memoryId;
        state.BudgetId = budget.Id;
        state.ParentId = parentId;
        state.Name = new Name(name);
        return id;
    }

    public static MemoryBudget GetBudget(ref MemoryAllocatorState state)
    {
        return new MemoryBudget(state.BudgetId);
    }

    public static int GetCallSite(
        ref MemoryAllocatorState state,
        string file,
        int line)
    {
        if (!Checks.IsEnabled && MemoryRegistry.GetInstance(state.MemoryId).IsRecordingEvents == 0)
        {
            return 0;
        }

        return MemoryRegistry.GetCallSite(file, line);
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

        var callSites = new Dictionary<int, int>();
        var count = CountLeaks(allocatorId, callSites);
        foreach (var childId in childIds)
        {
            count += CountLeaks(childId, callSites);
        }

        if (count == 0)
        {
            return;
        }

        ref var state = ref MemoryRegistry.GetAllocator(allocatorId);
        var text = new System.Text.StringBuilder();
        foreach (var (callSite, blockCount) in callSites.OrderByDescending(static pair => pair.Value))
        {
            var site = MemoryRegistry.FindCallSite(callSite);
            _ = text.Append(System.Globalization.CultureInfo.InvariantCulture, $"\n  {blockCount} from {(site.File.Length == 0 ? "an unknown place" : $"{site.File}:{site.Line}")}");
        }

        Checks.Fail($"The allocator '{state.Name}' was disposed of with {count} blocks that were never given back:{text}");
    }

    private static int CountLeaks(int allocatorId, Dictionary<int, int> callSites)
    {
        return MemoryRegistry.CountLiveBlocks(allocatorId, callSites);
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
