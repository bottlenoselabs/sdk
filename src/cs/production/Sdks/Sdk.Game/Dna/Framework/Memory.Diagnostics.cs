// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Text.Json;

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

public static unsafe partial class Memory
{
    private const int MostUsedCallSiteCount = 8;

    public static int AllocatorCount
    {
        get
        {
            var count = 0;
            for (var id = 1; id <= MemoryRegistryFunctions.GetHighestAllocatorId(); id++)
            {
                count += IsOwnRoot(id) ? 1 : 0;
            }

            return count;
        }
    }

    public static int GetStatistics(Span<MemoryAllocatorStatistics> destination)
    {
        var count = 0;
        for (var id = 1; id <= MemoryRegistryFunctions.GetHighestAllocatorId() && count < destination.Length; id++)
        {
            if (IsOwnRoot(id))
            {
                GetStatistics(id, out destination[count++]);
            }
        }

        return count;
    }

    public static int ReadEvents(Span<MemoryEvent> destination)
    {
        ref var memory = ref State;
        var threadCount = Volatile.Read(ref memory.ThreadCount);
        var capacity = memory.EventCapacity;
        var available = 0L;
        for (var i = 0; i < threadCount; i++)
        {
            available += Math.Min(Volatile.Read(ref memory.Threads[i].EventCount), capacity);
        }

        if (available == 0 || destination.IsEmpty)
        {
            return 0;
        }

        var scratch = Allocator.Allocate<MemoryEvent>((int)available);
        var timestampsScratch = Allocator.Allocate<long>((int)available);
        var events = scratch.AsSpan<MemoryEvent>();
        var timestamps = timestampsScratch.AsSpan<long>();
        var count = 0;
        for (var i = 0; i < threadCount; i++)
        {
            ref var thread = ref memory.Threads[i];
            var written = Volatile.Read(ref thread.EventCount);
            var ring = new ReadOnlySpan<MemoryEvent>((void*)thread.Events, capacity);
            var first = Math.Max(0, written - capacity);
            var length = (int)Math.Min(written - first, events.Length - count);
            var start = (int)(first % capacity);
            var firstPart = Math.Min(length, capacity - start);
            ring.Slice(start, firstPart).CopyTo(events[count..]);
            ring[..(length - firstPart)].CopyTo(events[(count + firstPart)..]);
            count += length;
        }

        events = events[..count];
        for (var i = 0; i < count; i++)
        {
            timestamps[i] = events[i].Timestamp;
        }

        timestamps[..count].Sort(events);
        var newest = events[Math.Max(0, count - destination.Length)..];
        newest.CopyTo(destination);
        Allocator.Free(timestampsScratch);
        Allocator.Free(scratch);
        return newest.Length;
    }

    public static void WriteJson(Utf8JsonWriter writer)
    {
        var cpu = Cpu;
        var gpu = Gpu;
        writer.WriteStartObject();
        writer.WriteNumber("frame"u8, FrameNumber);
        writer.WriteNumber("size"u8, Size);
        writer.WriteNumber("recommendedSize"u8, RecommendedSize);
        writer.WriteNumber("minimumSize"u8, MinimumSize);
        writer.WriteBoolean("isStruggling"u8, IsStruggling);
        writer.WriteStartObject("cpu"u8);
        writer.WriteNumber("totalRam"u8, cpu.TotalRam);
        writer.WriteNumber("availableRam"u8, cpu.GetAvailableRam());
        writer.WriteNumber("pageSize"u8, cpu.PageSize);
        writer.WriteNumber("largePageSize"u8, cpu.LargePageSize);
        writer.WriteNumber("cacheLineSize"u8, cpu.CacheLineSize);
        writer.WriteNumber("l1DataCacheSize"u8, cpu.L1DataCacheSize);
        writer.WriteNumber("l2CacheSize"u8, cpu.L2CacheSize);
        writer.WriteNumber("l3CacheSize"u8, cpu.L3CacheSize);
        writer.WriteEndObject();
        writer.WriteStartObject("gpu"u8);
        writer.WriteBoolean("isKnown"u8, gpu.IsKnown);
        writer.WriteBoolean("isUnified"u8, gpu.IsUnified);
        writer.WriteNumber("budget"u8, gpu.Budget);
        writer.WriteNumber("used"u8, gpu.GetUsed());
        writer.WriteEndObject();
        writer.WriteStartArray("budgets"u8);
        foreach (var budget in Budgets)
        {
            writer.WriteStartObject();
            writer.WriteString("name"u8, budget.Name.AsUtf8());
            writer.WriteNumber("limit"u8, budget.Limit);
            writer.WriteNumber("allocated"u8, budget.Allocated);
            writer.WriteNumber("peak"u8, budget.Peak);
            writer.WriteBoolean("isOver"u8, budget.IsOver);
            writer.WriteNumber("overCount"u8, budget.OverCount);
            writer.WriteBoolean("isMeasured"u8, budget.IsMeasured);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("allocators"u8);
        var statisticsScratch = Allocator.Allocate<MemoryAllocatorStatistics>(Math.Max(AllocatorCount, 1));
        var statistics = statisticsScratch.AsSpan<MemoryAllocatorStatistics>();
        foreach (ref readonly var allocator in statistics[..GetStatistics(statistics)])
        {
            writer.WriteStartObject();
            writer.WriteNumber("id"u8, allocator.Id);
            writer.WriteString("name"u8, allocator.Name.AsUtf8());
            writer.WriteString("budget"u8, allocator.Budget.AsUtf8());
            writer.WriteNumber("allocatedBytes"u8, allocator.AllocatedBytes);
            writer.WriteNumber("peakBytes"u8, allocator.PeakBytes);
            writer.WriteNumber("capacityBytes"u8, allocator.CapacityBytes);
            writer.WriteNumber("allocations"u8, allocator.AllocationCount);
            writer.WriteNumber("frees"u8, allocator.FreeCount);
            writer.WriteNumber("resets"u8, allocator.ResetCount);
            writer.WriteNumber("live"u8, allocator.LiveCount);
            WriteMostUsedCallSites(writer, allocator.Id);
            writer.WriteEndObject();
        }

        Allocator.Free(statisticsScratch);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public static void WriteTrace(Utf8JsonWriter writer)
    {
        ref var memory = ref State;
        var scratch = Allocator.Allocate<MemoryEvent>(memory.EventCapacity * Math.Max(Volatile.Read(ref memory.ThreadCount), 1));
        var events = scratch.AsSpan<MemoryEvent>();
        var count = ReadEvents(events);
        writer.WriteStartObject();
        writer.WriteNumber("timestampFrequency"u8, Stopwatch.Frequency);
        writer.WriteStartArray("events"u8);
        foreach (ref readonly var e in events[..count])
        {
            ref var allocator = ref MemoryRegistryFunctions.GetAllocator(e.AllocatorId);
            var isKnown = MemoryRegistryFunctions.TryFindCallSite(e.CallSite, out var file, out var line);
            writer.WriteStartObject();
            writer.WriteNumber("timestamp"u8, e.Timestamp);
            writer.WriteNumber("frame"u8, e.Frame);
            writer.WriteString("kind"u8, MemoryKindNames.Get(e.Kind));
            writer.WriteNumber("allocator"u8, e.AllocatorId);
            writer.WriteString("allocatorName"u8, allocator.Name.AsUtf8());
            writer.WriteNumber("size"u8, e.Size);
            writer.WriteNumber("thread"u8, e.ThreadIndex);
            if (isKnown)
            {
                writer.WriteString("file"u8, file);
                writer.WriteNumber("line"u8, line);
            }

            writer.WriteEndObject();
        }

        Allocator.Free(scratch);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static bool IsOwnRoot(int id)
    {
        ref var state = ref MemoryRegistryFunctions.GetAllocator(id);
        return state.IsAlive != 0 && state.ParentId == 0;
    }

    private static void GetStatistics(int id, out MemoryAllocatorStatistics statistics)
    {
        ref var state = ref MemoryRegistryFunctions.GetAllocator(id);
        var totals = default(MemoryAllocatorTotals);
        totals.Add(id);
        var highestId = MemoryRegistryFunctions.GetHighestAllocatorId();
        for (var childId = id + 1; childId <= highestId; childId++)
        {
            ref var child = ref MemoryRegistryFunctions.GetAllocator(childId);
            if (child.IsAlive != 0 && child.ParentId == id)
            {
                totals.Add(childId);
            }
        }

        statistics = new MemoryAllocatorStatistics(
            id,
            in state.Name,
            in MemoryRegistryFunctions.GetBudget(state.BudgetId).Name,
            totals.AllocatedBytes,
            totals.PeakBytes,
            totals.CapacityBytes,
            totals.AllocationCount,
            totals.FreeCount,
            totals.ResetCount,
            totals.LiveCount);
    }

    private static void WriteMostUsedCallSites(Utf8JsonWriter writer, int allocatorId)
    {
        using var counts = MemoryCallSiteCounts.Create();
        var total = MemoryRegistryFunctions.CountLiveBlocks(allocatorId, counts);

        if (total == 0)
        {
            return;
        }

        writer.WriteStartArray("liveBlocksFrom"u8);
        for (var n = 0; n < MostUsedCallSiteCount; n++)
        {
            var count = counts.TakeLargest(out var callSite);
            if (count == 0)
            {
                break;
            }

            _ = MemoryRegistryFunctions.TryFindCallSite(callSite, out var file, out var line);
            writer.WriteStartObject();
            writer.WriteString("file"u8, file);
            writer.WriteNumber("line"u8, line);
            writer.WriteNumber("blocks"u8, count);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }
}
