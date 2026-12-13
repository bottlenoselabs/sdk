// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

internal static unsafe class MemoryHeapFunctions
{
    public const nuint RegionSize = 1024 * 1024;
    public const nuint LargestChunkSize = RegionSize / 4;

    private const nuint FreeFlag = 1;
    private static readonly nuint SizeMask = ~(nuint)15;
    private const nuint ChunkHeaderSize = 16;
    private const nuint SmallestChunkSize = 32;
    private const nuint RegionHeaderSize = 32;

    public static bool IsInRegion(nuint size, nuint alignment)
    {
        return GetChunkSize(size) + (alignment > ChunkHeaderSize ? alignment + SmallestChunkSize : 0) <= LargestChunkSize;
    }

    public static byte* Allocate(
        ref MemoryAllocatorState state,
        nuint size,
        nuint alignment)
    {
        var chunkSize = GetChunkSize(size);
        state.Lock.Enter();
        var payload = TakeChunk(ref state, chunkSize, alignment);
        if (payload == null && AddRegion(ref state))
        {
            payload = TakeChunk(ref state, chunkSize, alignment);
        }

        state.Lock.Exit();
        if (payload != null)
        {
            NativeMemory.Clear(payload, size);
        }

        return payload;
    }

    public static void Free(ref MemoryAllocatorState state, byte* payload)
    {
        var chunk = payload - ChunkHeaderSize;
        if (Checks.IsEnabled)
        {
            NativeMemory.Fill(payload, GetSize(chunk) - ChunkHeaderSize, MemoryAllocatorFunctions.FreedPattern);
        }

        state.Lock.Enter();
        var size = GetSize(chunk);
        var next = chunk + size;
        if (IsFree(next))
        {
            RemoveFree(ref state, next);
            size += GetSize(next);
        }

        var previousSize = GetHeader(chunk)->PreviousSize;
        if (previousSize != 0 && IsFree(chunk - previousSize))
        {
            chunk -= previousSize;
            RemoveFree(ref state, chunk);
            size += previousSize;
        }

        SetHeader(chunk, size, isFree: true);
        GetHeader(chunk + size)->PreviousSize = size;
        if (GetHeader(chunk)->PreviousSize == 0 && GetSize(chunk + size) == 0 && RemoveRegion(ref state, chunk - RegionHeaderSize))
        {
            state.Lock.Exit();
            return;
        }

        AddFree(ref state, chunk);
        state.Lock.Exit();
    }

    public static void Destroy(ref MemoryAllocatorState state)
    {
        var region = state.Regions;
        while (region != null)
        {
            var next = ((MemoryHeapRegion*)region)->Next;
            _ = MemoryAllocatorFunctions.FreeFrom(state.SourceId, region, ((MemoryHeapRegion*)region)->Size, 0);
            region = next;
        }

        state.Regions = null;
        state.FreeChunks = null;
    }

    private static byte* TakeChunk(
        ref MemoryAllocatorState state,
        nuint chunkSize,
        nuint alignment)
    {
        for (var chunk = state.FreeChunks; chunk != null; chunk = GetLinks(chunk)->Next)
        {
            var gap = GetGap(chunk, alignment);
            var size = GetSize(chunk);
            if (size < gap + chunkSize)
            {
                continue;
            }

            RemoveFree(ref state, chunk);
            if (gap != 0)
            {
                SetHeader(chunk, gap, isFree: true);
                AddFree(ref state, chunk);
                chunk += gap;
                size -= gap;
                GetHeader(chunk)->PreviousSize = gap;
                GetHeader(chunk + size)->PreviousSize = size;
            }

            if (size - chunkSize >= SmallestChunkSize)
            {
                var rest = chunk + chunkSize;
                SetHeader(rest, size - chunkSize, isFree: true);
                GetHeader(rest)->PreviousSize = chunkSize;
                GetHeader(rest + (size - chunkSize))->PreviousSize = size - chunkSize;
                AddFree(ref state, rest);
                size = chunkSize;
            }

            SetHeader(chunk, size, isFree: false);
            return chunk + ChunkHeaderSize;
        }

        return null;
    }

    private static bool AddRegion(ref MemoryAllocatorState state)
    {
        var region = MemoryAllocatorFunctions.AllocateFrom(state.SourceId, RegionSize, (nuint)MemoryAllocatorFunctions.MaximumAlignment, 0);
        if (region == null)
        {
            return false;
        }

        var header = (MemoryHeapRegion*)region;
        header->Next = state.Regions;
        header->Size = RegionSize;
        state.Regions = region;
        _ = Interlocked.Add(ref state.CapacityBytes, (long)RegionSize);

        var chunk = region + RegionHeaderSize;
        var size = RegionSize - RegionHeaderSize - ChunkHeaderSize;
        SetHeader(chunk, size, isFree: true);
        GetHeader(chunk)->PreviousSize = 0;
        SetHeader(chunk + size, 0, isFree: false);
        GetHeader(chunk + size)->PreviousSize = size;
        AddFree(ref state, chunk);
        return true;
    }

    private static bool RemoveRegion(ref MemoryAllocatorState state, byte* region)
    {
        if (state.Regions == region && ((MemoryHeapRegion*)region)->Next == null)
        {
            return false;
        }

        var next = ((MemoryHeapRegion*)region)->Next;
        if (state.Regions == region)
        {
            state.Regions = next;
        }
        else
        {
            var previous = (MemoryHeapRegion*)state.Regions;
            while (previous->Next != region)
            {
                previous = (MemoryHeapRegion*)previous->Next;
            }

            previous->Next = next;
        }
        _ = Interlocked.Add(ref state.CapacityBytes, -(long)RegionSize);
        _ = MemoryAllocatorFunctions.FreeFrom(state.SourceId, region, RegionSize, 0);
        return true;
    }

    private static nuint GetChunkSize(nuint size)
    {
        return Math.Max(MemoryAllocatorFunctions.AlignUp(Math.Max(size, 1), ChunkHeaderSize) + ChunkHeaderSize, SmallestChunkSize);
    }

    private static nuint GetGap(byte* chunk, nuint alignment)
    {
        if (alignment <= ChunkHeaderSize)
        {
            return 0;
        }

        var payload = MemoryAllocatorFunctions.AlignUp(chunk + ChunkHeaderSize, alignment);
        var gap = (nuint)(payload - ChunkHeaderSize - chunk);
        return gap is 0 or >= SmallestChunkSize ? gap : gap + alignment;
    }

    private static MemoryHeapChunk* GetHeader(byte* chunk)
    {
        return (MemoryHeapChunk*)chunk;
    }

    private static MemoryHeapFreeLinks* GetLinks(byte* chunk)
    {
        return (MemoryHeapFreeLinks*)(chunk + ChunkHeaderSize);
    }

    private static nuint GetSize(byte* chunk)
    {
        return GetHeader(chunk)->SizeAndFlags & SizeMask;
    }

    private static bool IsFree(byte* chunk)
    {
        return (GetHeader(chunk)->SizeAndFlags & FreeFlag) != 0;
    }

    private static void SetHeader(
        byte* chunk,
        nuint size,
        bool isFree)
    {
        GetHeader(chunk)->SizeAndFlags = size | (isFree ? FreeFlag : 0);
    }

    private static void AddFree(ref MemoryAllocatorState state, byte* chunk)
    {
        var links = GetLinks(chunk);
        links->Next = state.FreeChunks;
        links->Previous = null;
        if (state.FreeChunks != null)
        {
            GetLinks(state.FreeChunks)->Previous = chunk;
        }

        state.FreeChunks = chunk;
    }

    private static void RemoveFree(ref MemoryAllocatorState state, byte* chunk)
    {
        var links = GetLinks(chunk);
        if (links->Previous != null)
        {
            GetLinks(links->Previous)->Next = links->Next;
        }
        else
        {
            state.FreeChunks = links->Next;
        }

        if (links->Next != null)
        {
            GetLinks(links->Next)->Previous = links->Previous;
        }
    }
}
