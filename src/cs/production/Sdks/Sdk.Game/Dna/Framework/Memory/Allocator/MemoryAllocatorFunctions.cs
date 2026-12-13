// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

internal static unsafe class MemoryAllocatorFunctions
{
    public const byte FreedPattern = 0xDD;

    public static readonly int MaximumAlignment = Environment.SystemPageSize;

    private const int LeakTextLength = 2048;

    private const nuint OffsetSize = sizeof(uint);

    public static int Create(
        MemoryBudget budget,
        int sourceId,
        StringName name,
        int parentId)
    {
        var id = MemoryRegistryFunctions.AddAllocator();
        if (id == 0)
        {
            Checks.Fail("The engine has {0} memory allocators at most, and making '{1}' would be one more."u8, MemoryRegistryFunctions.MaximumAllocatorCount, name);
            return 0;
        }

        ref var state = ref MemoryRegistryFunctions.GetAllocator(id);
        state.BudgetId = budget.Id;
        state.SourceId = sourceId;
        state.ParentId = parentId;
        state.Name = name;
        return id;
    }

    public static void Destroy(int id)
    {
        ref var state = ref MemoryRegistryFunctions.GetAllocator(id);
        if (state.Start != null)
        {
            _ = FreeFrom(state.SourceId, state.Start, state.Capacity, 0);
            state.Start = null;
        }

        if (state.Regions != null)
        {
            MemoryHeapFunctions.Destroy(ref state);
        }

        MemoryRegistryFunctions.RemoveAllocator(id);
    }

    public static MemoryBudget GetBudget(ref MemoryAllocatorState state)
    {
        return new MemoryBudget(state.BudgetId);
    }

    public static byte* AllocateFrom(
        int sourceId,
        nuint size,
        nuint alignment,
        int callSite)
    {
        var address = AllocateAligned(size, alignment);
        if (address == null)
        {
            return null;
        }

        NativeMemory.Clear(address, size);
        ref var source = ref MemoryRegistryFunctions.GetAllocator(sourceId);
        AddAllocated(ref source, (long)size);
        _ = Interlocked.Add(ref source.CapacityBytes, (long)size);
        GetBudget(ref source).Add((long)size);
        if (Checks.IsEnabled)
        {
            Track(sourceId, address, callSite);
        }

        Record(ref source, sourceId, MemoryEventKind.Allocate, (long)size, callSite);
        return address;
    }

    public static byte* ReallocateFrom(
        int sourceId,
        byte* address,
        nuint oldSize,
        nuint size,
        nuint alignment,
        int callSite)
    {
        ref var source = ref MemoryRegistryFunctions.GetAllocator(sourceId);
        if (Checks.IsEnabled && !Untrack(sourceId, address))
        {
            Checks.Fail("A block was given to the allocator '{0}' to grow that it isn't lending: it was given back already, or it's from another allocator."u8, source.Name);
            return null;
        }

        var moved = ReallocateAligned(address, oldSize, size, alignment);
        if (moved == null)
        {
            if (Checks.IsEnabled)
            {
                Track(sourceId, address, callSite);
            }

            return null;
        }

        if (size > oldSize)
        {
            NativeMemory.Clear(moved + oldSize, size - oldSize);
        }

        var change = (long)size - (long)oldSize;
        _ = Interlocked.Add(ref source.AllocatedBytes, change);
        _ = Interlocked.Add(ref source.CapacityBytes, change);
        GetBudget(ref source).Add(change);
        if (Checks.IsEnabled)
        {
            Track(sourceId, moved, callSite);
        }

        Record(ref source, sourceId, MemoryEventKind.Allocate, (long)size, callSite);
        return moved;
    }

    public static bool FreeFrom(
        int sourceId,
        byte* address,
        nuint size,
        int callSite)
    {
        ref var source = ref MemoryRegistryFunctions.GetAllocator(sourceId);
        if (source.IsAlive == 0)
        {
            FreeAligned(address);
            return true;
        }

        if (Checks.IsEnabled && !Untrack(sourceId, address))
        {
            return false;
        }

        if (Checks.IsEnabled)
        {
            NativeMemory.Fill(address, size, FreedPattern);
        }

        FreeAligned(address);
        AddFreed(ref source, (long)size);
        _ = Interlocked.Add(ref source.CapacityBytes, -(long)size);
        GetBudget(ref source).Add(-(long)size);
        Record(ref source, sourceId, MemoryEventKind.Free, (long)size, callSite);
        return true;
    }

    public static bool IsValidRequest(int size, int alignment)
    {
        return size >= 0 && IsPowerOfTwo(alignment) && alignment <= MaximumAlignment;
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
        ref var memory = ref MemoryRegistryFunctions.GetState();
        if (memory.IsRecordingEvents == 0)
        {
            return;
        }

        ref var thread = ref MemoryThreadFunctions.Find();
        if (Unsafe.IsNullRef(ref thread) || thread.Events == 0)
        {
            return;
        }

        var count = thread.EventCount;
        ((MemoryEvent*)thread.Events)[count % memory.EventCapacity] = new MemoryEvent(
            Stopwatch.GetTimestamp(),
            Volatile.Read(ref memory.Frame),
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
        MemoryRegistryFunctions.Track(allocatorId, address, callSite);
    }

    public static bool Untrack(int allocatorId, byte* address)
    {
        return MemoryRegistryFunctions.Untrack(allocatorId, address);
    }

    public static void ReportLeaks(int allocatorId)
    {
        if (!Checks.IsEnabled)
        {
            return;
        }

        using var callSites = MemoryCallSiteCounts.Create();
        var count = MemoryRegistryFunctions.CountLiveBlocks(allocatorId, callSites);

        if (count == 0)
        {
            return;
        }

        Span<byte> text = stackalloc byte[LeakTextLength];
        var length = 0;
        var isWhole = true;
        for (var blockCount = callSites.TakeLargest(out var callSite); blockCount > 0 && isWhole; blockCount = callSites.TakeLargest(out callSite))
        {
            length += StringUtf8.Format(
                text[length..],
                "\n  {0} from {1}"u8,
                2,
                blockCount,
                new MemoryCallSite(callSite),
                default(StringNoValue),
                default(StringNoValue),
                out isWhole);
        }

        ref var state = ref MemoryRegistryFunctions.GetAllocator(allocatorId);
        Checks.Fail("The allocator '{0}' was disposed of with {1} blocks that were never given back:{2}"u8, state.Name, count, new StringFormatValue(text[..length]));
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

    private static byte* AllocateAligned(nuint size, nuint alignment)
    {
        var raw = (byte*)NativeMemory.Alloc(GetUnalignedSize(size, alignment));
        if (raw == null)
        {
            return null;
        }

        var aligned = Align(raw, alignment);
        SetOffset(aligned, raw);
        return aligned;
    }

    private static byte* ReallocateAligned(
        byte* address,
        nuint oldSize,
        nuint size,
        nuint alignment)
    {
        var oldOffset = GetOffset(address);
        var raw = (byte*)NativeMemory.Realloc(address - oldOffset, GetUnalignedSize(size, Math.Max(alignment, oldOffset)));
        if (raw == null)
        {
            return null;
        }

        var aligned = Align(raw, alignment);
        var keptSize = Math.Min(oldSize, size);
        if (aligned != raw + oldOffset && keptSize > 0)
        {
            Buffer.MemoryCopy(raw + oldOffset, aligned, keptSize, keptSize);
        }

        SetOffset(aligned, raw);
        return aligned;
    }

    private static void FreeAligned(byte* address)
    {
        NativeMemory.Free(address - GetOffset(address));
    }

    private static nuint GetUnalignedSize(nuint size, nuint alignment)
    {
        return Math.Max(size, 1) + alignment + OffsetSize;
    }

    private static byte* Align(byte* raw, nuint alignment)
    {
        return AlignUp(raw + OffsetSize, alignment);
    }

    private static void SetOffset(byte* aligned, byte* raw)
    {
        Unsafe.WriteUnaligned(aligned - OffsetSize, (uint)(aligned - raw));
    }

    private static nuint GetOffset(byte* address)
    {
        return Unsafe.ReadUnaligned<uint>(address - OffsetSize);
    }
}
