// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Tracking;

internal unsafe struct MemoryRegistry
{
    public const int MaximumMemoryCount = 256;
    public const int MaximumBudgetCount = 4096;
    public const int MaximumAllocatorCount = 65536;

    private const string NoMemoryForRecords = "The engine couldn't reserve memory for its memory module's own records.";

    private static readonly MemoryRegistry* Instance = Create();

    private MemoryLock _lock;
    private MemoryIdStack _memoryIds;
    private MemoryIdStack _budgetIds;
    private MemoryIdStack _allocatorIds;
    private MemoryInstanceState* _instances;
    private MemoryBudgetState* _budgets;
    private NativeAllocatorState* _allocators;
    private MemoryCallSites _callSites;
    private MemoryLiveBlockShards _liveBlocks;

    public static ref MemoryInstanceState GetInstance(int id)
    {
        return ref Instance->_instances[id];
    }

    public static ref MemoryBudgetState GetBudget(int id)
    {
        return ref Instance->_budgets[id];
    }

    public static ref NativeAllocatorState GetAllocator(int id)
    {
        return ref Instance->_allocators[id];
    }

    public static bool IsMemoryAlive(int id, int generation)
    {
        if (id <= 0 || id >= MaximumMemoryCount)
        {
            return false;
        }

        var state = Instance->_instances + id;
        return Volatile.Read(ref state->IsAlive) != 0 && state->Generation == generation;
    }

    public static bool IsAllocatorAlive(int id, int generation)
    {
        if (id <= 0 || id >= MaximumAllocatorCount)
        {
            return false;
        }

        var state = Instance->_allocators + id;
        return state->IsAlive != 0 && state->Generation == generation;
    }

    public static int AddMemory()
    {
        var registry = Instance;
        registry->_lock.Enter();
        var id = registry->_memoryIds.Take();
        if (id != 0)
        {
            var state = registry->_instances + id;
            var generation = state->Generation + 1;
            *state = default;
            state->Generation = generation;
            Volatile.Write(ref state->IsAlive, 1);
        }

        registry->_lock.Exit();
        return id;
    }

    public static void RemoveMemory(int id)
    {
        var registry = Instance;
        registry->_lock.Enter();
        Volatile.Write(ref registry->_instances[id].IsAlive, 0);
        registry->_memoryIds.Give(id);
        registry->_lock.Exit();
    }

    public static int AddBudget()
    {
        var registry = Instance;
        registry->_lock.Enter();
        var id = registry->_budgetIds.Take();
        if (id != 0)
        {
            var state = registry->_budgets + id;
            var generation = state->Generation + 1;
            *state = default;
            state->Generation = generation;
            state->IsAlive = 1;
        }

        registry->_lock.Exit();
        return id;
    }

    public static void RemoveBudget(int id)
    {
        var registry = Instance;
        registry->_lock.Enter();
        registry->_budgets[id].IsAlive = 0;
        registry->_budgetIds.Give(id);
        registry->_lock.Exit();
    }

    public static int AddAllocator()
    {
        var registry = Instance;
        registry->_lock.Enter();
        var id = registry->_allocatorIds.Take();
        if (id != 0)
        {
            var state = registry->_allocators + id;
            var generation = state->Generation + 1;
            *state = default;
            state->Generation = generation;
            state->IsAlive = 1;
        }

        registry->_lock.Exit();
        return id;
    }

    public static void RemoveAllocator(int id)
    {
        var registry = Instance;
        var state = registry->_allocators + id;
        if (Volatile.Read(ref state->TrackedCount) > 0)
        {
            for (var i = 0; i < MemoryLiveBlockShards.Count; i++)
            {
                ref var shard = ref registry->_liveBlocks[i];
                shard.Lock.Enter();
                _ = shard.RemoveAll(id);
                shard.Lock.Exit();
            }

            Volatile.Write(ref state->TrackedCount, 0);
        }

        registry->_lock.Enter();
        state->IsAlive = 0;
        registry->_allocatorIds.Give(id);
        registry->_lock.Exit();
    }

    public static int GetHighestAllocatorId()
    {
        return Volatile.Read(ref Instance->_allocatorIds.Next) - 1;
    }

    public static int GetCallSite(ReadOnlySpan<byte> file, int line)
    {
        return Instance->_callSites.Get(file, line);
    }

    public static bool TryFindCallSite(
        int id,
        out ReadOnlySpan<byte> file,
        out int line)
    {
        return Instance->_callSites.TryFind(id, out file, out line);
    }

    public static void Track(
        int allocatorId,
        byte* address,
        int callSite)
    {
        ref var shard = ref GetShard(address);
        shard.Lock.Enter();
        shard.Add((nint)address, allocatorId, callSite);
        shard.Lock.Exit();
        _ = Interlocked.Increment(ref GetAllocator(allocatorId).TrackedCount);
    }

    public static bool Untrack(int allocatorId, byte* address)
    {
        ref var shard = ref GetShard(address);
        shard.Lock.Enter();
        var isRemoved = shard.Remove((nint)address, allocatorId);
        shard.Lock.Exit();
        if (isRemoved)
        {
            _ = Interlocked.Decrement(ref GetAllocator(allocatorId).TrackedCount);
        }

        return isRemoved;
    }

    public static int CountLiveBlocks(int allocatorId, MemoryCallSiteCounts callSites)
    {
        var registry = Instance;
        if (Volatile.Read(ref registry->_allocators[allocatorId].TrackedCount) == 0)
        {
            return 0;
        }

        var count = 0;
        for (var i = 0; i < MemoryLiveBlockShards.Count; i++)
        {
            ref var shard = ref registry->_liveBlocks[i];
            shard.Lock.Enter();
            for (var n = 0; n < shard.Capacity; n++)
            {
                var entry = shard.Entries + n;
                if (entry->Address is not MemoryLiveBlock.Empty and not MemoryLiveBlock.Removed && entry->AllocatorId == allocatorId)
                {
                    callSites.Add(entry->CallSite);
                    count++;
                }
            }

            shard.Lock.Exit();
        }

        return count;
    }

    private static ref MemoryLiveBlockShard GetShard(byte* address)
    {
        var index = (int)(((ulong)address * 0x9E3779B97F4A7C15UL) >> 58);
        return ref Instance->_liveBlocks[index];
    }

    private static MemoryRegistry* Create()
    {
        var registry = (MemoryRegistry*)ReserveMetadata((nuint)sizeof(MemoryRegistry));
        registry->_memoryIds = CreateIdStack(MaximumMemoryCount);
        registry->_budgetIds = CreateIdStack(MaximumBudgetCount);
        registry->_allocatorIds = CreateIdStack(MaximumAllocatorCount);
        registry->_instances = (MemoryInstanceState*)ReserveMetadata((nuint)(sizeof(MemoryInstanceState) * MaximumMemoryCount));
        registry->_budgets = (MemoryBudgetState*)ReserveMetadata((nuint)(sizeof(MemoryBudgetState) * MaximumBudgetCount));
        registry->_allocators = (NativeAllocatorState*)ReserveMetadata((nuint)(sizeof(NativeAllocatorState) * MaximumAllocatorCount));
        registry->_callSites.Initialize(ReserveMetadata(MemoryCallSites.GetSize()));
        return registry;
    }

    private static MemoryIdStack CreateIdStack(int maximum)
    {
        return new MemoryIdStack
        {
            Ids = (int*)ReserveMetadata((nuint)(sizeof(int) * maximum)),
            Next = 1,
            Maximum = maximum
        };
    }

    private static byte* ReserveMetadata(nuint size)
    {
        var pageSize = MemoryPages.RoundUp(size);
        var address = MemoryPages.Reserve(pageSize);
        if (address == null || !MemoryPages.Commit(address, pageSize))
        {
            Environment.FailFast(NoMemoryForRecords);
        }

        return address;
    }
}
