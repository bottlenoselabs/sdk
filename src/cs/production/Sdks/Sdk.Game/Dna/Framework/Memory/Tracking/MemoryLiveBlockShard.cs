// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Tracking;

internal unsafe struct MemoryLiveBlockShard
{
    private const int FirstCapacity = 256;
    private const string NoMemoryForBlocks = "The engine couldn't reserve memory for the blocks that its allocators lend.";

    public MemoryLock Lock;
    public MemoryLiveBlock* Entries;
    public int Capacity;
    public int Count;
    public int RemovedCount;

    public void Add(
        nint address,
        int allocatorId,
        int callSite)
    {
        if ((Count + RemovedCount + 1) * 4 > Capacity * 3)
        {
            Resize(Count * 2 > Capacity ? Math.Max(Capacity * 2, FirstCapacity) : Math.Max(Capacity, FirstCapacity));
        }

        var mask = Capacity - 1;
        var index = Hash(address) & mask;
        var firstRemoved = -1;
        while (true)
        {
            var entry = Entries + index;
            if (entry->Address == address)
            {
                entry->AllocatorId = allocatorId;
                entry->CallSite = callSite;
                return;
            }

            if (entry->Address == MemoryLiveBlock.Removed && firstRemoved < 0)
            {
                firstRemoved = index;
            }
            else if (entry->Address == MemoryLiveBlock.Empty)
            {
                break;
            }

            index = (index + 1) & mask;
        }

        if (firstRemoved >= 0)
        {
            index = firstRemoved;
            RemovedCount--;
        }

        Entries[index] = new MemoryLiveBlock { Address = address, AllocatorId = allocatorId, CallSite = callSite };
        Count++;
    }

    public bool Remove(nint address, int allocatorId)
    {
        if (Count == 0)
        {
            return false;
        }

        var mask = Capacity - 1;
        var index = Hash(address) & mask;
        while (true)
        {
            var entry = Entries + index;
            if (entry->Address == MemoryLiveBlock.Empty)
            {
                return false;
            }

            if (entry->Address == address)
            {
                if (entry->AllocatorId != allocatorId)
                {
                    return false;
                }

                entry->Address = MemoryLiveBlock.Removed;
                Count--;
                RemovedCount++;
                return true;
            }

            index = (index + 1) & mask;
        }
    }

    public int RemoveAll(int allocatorId)
    {
        var removed = 0;
        for (var i = 0; i < Capacity && Count > 0; i++)
        {
            var entry = Entries + i;
            if (entry->Address is not MemoryLiveBlock.Empty and not MemoryLiveBlock.Removed && entry->AllocatorId == allocatorId)
            {
                entry->Address = MemoryLiveBlock.Removed;
                Count--;
                RemovedCount++;
                removed++;
            }
        }

        return removed;
    }

    private static int Hash(nint address)
    {
        return (int)(((ulong)address * 0x9E3779B97F4A7C15UL) >> 33);
    }

    private void Resize(int capacity)
    {
        var size = MemoryPages.RoundUp((nuint)(capacity * sizeof(MemoryLiveBlock)));
        var entries = (MemoryLiveBlock*)MemoryPages.Reserve(size);
        if (entries == null || !MemoryPages.Commit((byte*)entries, size))
        {
            Environment.FailFast(NoMemoryForBlocks);
        }

        var old = Entries;
        var oldCapacity = Capacity;
        Entries = entries;
        Capacity = capacity;
        Count = 0;
        RemovedCount = 0;
        for (var i = 0; i < oldCapacity; i++)
        {
            var entry = old[i];
            if (entry.Address is not MemoryLiveBlock.Empty and not MemoryLiveBlock.Removed)
            {
                Add(entry.Address, entry.AllocatorId, entry.CallSite);
            }
        }

        if (old != null)
        {
            MemoryPages.Release((byte*)old, MemoryPages.RoundUp((nuint)(oldCapacity * sizeof(MemoryLiveBlock))));
        }
    }
}
