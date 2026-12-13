// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Text.Json;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory;

public readonly unsafe partial struct MemoryManager
{
    private const int MostUsedCallSiteCount = 8;

    private static readonly Comparison<MemoryEvent> ByTimestamp = static (left, right) => left.Timestamp.CompareTo(right.Timestamp);

    public int AllocatorCount
    {
        get
        {
            var count = 0;
            for (var id = 1; id <= MemoryRegistry.GetHighestAllocatorId(); id++)
            {
                count += IsOwnRoot(id) ? 1 : 0;
            }

            return count;
        }
    }

    public int GetStatistics(Span<MemoryAllocatorStatistics> destination)
    {
        var count = 0;
        for (var id = 1; id <= MemoryRegistry.GetHighestAllocatorId() && count < destination.Length; id++)
        {
            if (IsOwnRoot(id))
            {
                destination[count++] = GetStatistics(id);
            }
        }

        return count;
    }

    public int ReadEvents(Span<MemoryEvent> destination)
    {
        ref var instance = ref Instance;
        var threadCount = Volatile.Read(ref instance.ThreadCount);
        var capacity = instance.EventCapacity;
        var available = 0L;
        for (var i = 0; i < threadCount; i++)
        {
            available += Math.Min(Volatile.Read(ref instance.Threads[i].EventCount), capacity);
        }

        if (available == 0 || destination.IsEmpty)
        {
            return 0;
        }

        var scratch = Heap.Allocate<MemoryEvent>((int)available);
        var events = scratch.AsSpan<MemoryEvent>();
        var count = 0;
        for (var i = 0; i < threadCount; i++)
        {
            ref var thread = ref instance.Threads[i];
            var written = Volatile.Read(ref thread.EventCount);
            for (var n = Math.Max(0, written - capacity); n < written && count < events.Length; n++)
            {
                events[count++] = ((MemoryEvent*)thread.Events)[n % capacity];
            }
        }

        events = events[..count];
        events.Sort(ByTimestamp);
        var newest = events[Math.Max(0, count - destination.Length)..];
        newest.CopyTo(destination);
        Heap.Free(scratch);
        return newest.Length;
    }

    public void WriteJson(Utf8JsonWriter writer)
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
            writer.WriteNumber("committed"u8, budget.Committed);
            writer.WriteNumber("peak"u8, budget.Peak);
            writer.WriteBoolean("isOver"u8, budget.IsOver);
            writer.WriteNumber("overCount"u8, budget.OverCount);
            writer.WriteBoolean("isMeasured"u8, budget.IsMeasured);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("allocators"u8);
        Span<MemoryAllocatorStatistics> statistics = new MemoryAllocatorStatistics[AllocatorCount];
        foreach (ref readonly var allocator in statistics[..GetStatistics(statistics)])
        {
            writer.WriteStartObject();
            writer.WriteNumber("id"u8, allocator.Id);
            writer.WriteString("kind"u8, allocator.Kind.ToString());
            writer.WriteString("name"u8, allocator.Name.AsUtf8());
            writer.WriteString("budget"u8, allocator.Budget.AsUtf8());
            writer.WriteNumber("allocatedBytes"u8, allocator.AllocatedBytes);
            writer.WriteNumber("peakBytes"u8, allocator.PeakBytes);
            writer.WriteNumber("committedBytes"u8, allocator.CommittedBytes);
            writer.WriteNumber("allocations"u8, allocator.AllocationCount);
            writer.WriteNumber("frees"u8, allocator.FreeCount);
            writer.WriteNumber("resets"u8, allocator.ResetCount);
            writer.WriteNumber("live"u8, allocator.LiveCount);
            WriteMostUsedCallSites(writer, allocator.Id);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public void WriteTrace(Utf8JsonWriter writer)
    {
        ref var instance = ref Instance;
        var events = new MemoryEvent[(long)instance.EventCapacity * Math.Max(Volatile.Read(ref instance.ThreadCount), 1)];
        var count = ReadEvents(events);
        writer.WriteStartObject();
        writer.WriteNumber("timestampFrequency"u8, Stopwatch.Frequency);
        writer.WriteStartArray("events"u8);
        foreach (ref readonly var e in events.AsSpan(0, count))
        {
            ref var allocator = ref MemoryRegistry.GetAllocator(e.AllocatorId);
            var isKnown = MemoryRegistry.TryFindCallSite(e.CallSite, out var file, out var line);
            writer.WriteStartObject();
            writer.WriteNumber("timestamp"u8, e.Timestamp);
            writer.WriteNumber("frame"u8, e.Frame);
            writer.WriteString("kind"u8, e.Kind.ToString());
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

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private bool IsOwnRoot(int id)
    {
        ref var state = ref MemoryRegistry.GetAllocator(id);
        return state.IsAlive != 0 && state.MemoryId == _id && state.ParentId == 0;
    }

    private MemoryAllocatorStatistics GetStatistics(int id)
    {
        ref var state = ref MemoryRegistry.GetAllocator(id);
        var statistics = Read(id);
        if (state.Kind == MemoryAllocatorKind.Heap)
        {
            for (var i = 0; i < state.ChildCount; i++)
            {
                statistics = Add(statistics, Read(state.ChildIds[i]));
            }
        }
        else if (state.Kind == MemoryAllocatorKind.Frame)
        {
            ref var instance = ref Instance;
            var threadCount = Volatile.Read(ref instance.ThreadCount);
            for (var i = 0; i < threadCount; i++)
            {
                ref var thread = ref instance.Threads[i];
                statistics = Add(statistics, Read(thread.SingleFrameStackId));
                statistics = Add(statistics, Read(thread.EvenFrameStackId));
                statistics = Add(statistics, Read(thread.OddFrameStackId));
            }
        }

        return statistics;
    }

    private static MemoryAllocatorStatistics Read(int id)
    {
        if (id == 0)
        {
            return default;
        }

        ref var state = ref MemoryRegistry.GetAllocator(id);
        return new MemoryAllocatorStatistics(
            id,
            state.Kind,
            state.Name,
            MemoryRegistry.GetBudget(state.BudgetId).Name,
            Volatile.Read(ref state.AllocatedBytes),
            Volatile.Read(ref state.PeakBytes),
            Volatile.Read(ref state.CommittedBytes),
            Volatile.Read(ref state.AllocationCount),
            Volatile.Read(ref state.FreeCount),
            Volatile.Read(ref state.ResetCount),
            Volatile.Read(ref state.LiveCount));
    }

    private static MemoryAllocatorStatistics Add(MemoryAllocatorStatistics total, MemoryAllocatorStatistics part)
    {
        return total with
        {
            AllocatedBytes = total.AllocatedBytes + part.AllocatedBytes,
            PeakBytes = total.PeakBytes + part.PeakBytes,
            CommittedBytes = total.CommittedBytes + part.CommittedBytes,
            AllocationCount = total.AllocationCount + part.AllocationCount,
            FreeCount = total.FreeCount + part.FreeCount,
            ResetCount = total.ResetCount + part.ResetCount,
            LiveCount = total.LiveCount + part.LiveCount
        };
    }

    private static void WriteMostUsedCallSites(Utf8JsonWriter writer, int allocatorId)
    {
        ref var state = ref MemoryRegistry.GetAllocator(allocatorId);
        var counts = new Dictionary<int, int>();
        AddCallSites(counts, allocatorId);
        for (var i = 0; i < state.ChildCount; i++)
        {
            AddCallSites(counts, state.ChildIds[i]);
        }

        if (counts.Count == 0)
        {
            return;
        }

        writer.WriteStartArray("liveBlocksFrom"u8);
        foreach (var (callSite, count) in counts.OrderByDescending(static pair => pair.Value).Take(MostUsedCallSiteCount))
        {
            _ = MemoryRegistry.TryFindCallSite(callSite, out var file, out var line);
            writer.WriteStartObject();
            writer.WriteString("file"u8, file);
            writer.WriteNumber("line"u8, line);
            writer.WriteNumber("blocks"u8, count);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void AddCallSites(Dictionary<int, int> counts, int allocatorId)
    {
        _ = MemoryRegistry.CountLiveBlocks(allocatorId, counts);
    }
}
