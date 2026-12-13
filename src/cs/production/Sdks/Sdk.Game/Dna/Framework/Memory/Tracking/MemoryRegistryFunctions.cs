// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

internal static unsafe class MemoryRegistryFunctions
{
    public const int MaximumBudgetCount = 4096;
    public const int MaximumAllocatorCount = 65536;

    private const string NoMemoryForRecords = "The engine couldn't reserve memory for its memory module's own records.";

    private static readonly MemoryRegistryState* Registry = Create();

    public static ref MemoryState GetState()
    {
        return ref *Registry->State;
    }

    public static ref MemoryBudgetState GetBudget(int id)
    {
        return ref Registry->Budgets[id];
    }

    public static ref MemoryAllocatorState GetAllocator(int id)
    {
        return ref Registry->Allocators[id];
    }

    public static bool IsStateAlive()
    {
        return Volatile.Read(ref Registry->State->IsAlive) != 0;
    }

    public static bool IsAllocatorAlive(int id, int generation)
    {
        if (id <= 0 || id >= MaximumAllocatorCount)
        {
            return false;
        }

        var state = Registry->Allocators + id;
        return state->IsAlive != 0 && state->Generation == generation;
    }

    public static void BeginMemory()
    {
        var registry = Registry;
        registry->Lock.Enter();
        var state = registry->State;
        var generation = state->Generation + 1;
        *state = default;
        state->Generation = generation;
        Volatile.Write(ref state->IsAlive, 1);
        registry->Lock.Exit();
    }

    public static void EndMemory()
    {
        var registry = Registry;
        registry->Lock.Enter();
        Volatile.Write(ref registry->State->IsAlive, 0);
        registry->Lock.Exit();
    }

    public static int AddBudget()
    {
        var registry = Registry;
        registry->Lock.Enter();
        var id = registry->BudgetIds.Take();
        if (id != 0)
        {
            var state = registry->Budgets + id;
            var generation = state->Generation + 1;
            *state = default;
            state->Generation = generation;
            state->IsAlive = 1;
        }

        registry->Lock.Exit();
        return id;
    }

    public static void RemoveBudget(int id)
    {
        var registry = Registry;
        registry->Lock.Enter();
        registry->Budgets[id].IsAlive = 0;
        registry->BudgetIds.Give(id);
        registry->Lock.Exit();
    }

    public static int AddAllocator()
    {
        var registry = Registry;
        registry->Lock.Enter();
        var id = registry->AllocatorIds.Take();
        if (id != 0)
        {
            var state = registry->Allocators + id;
            var generation = state->Generation + 1;
            *state = default;
            state->Generation = generation;
            state->IsAlive = 1;
        }

        registry->Lock.Exit();
        return id;
    }

    public static void RemoveAllocator(int id)
    {
        var registry = Registry;
        var state = registry->Allocators + id;
        if (Volatile.Read(ref state->TrackedCount) > 0)
        {
            for (var i = 0; i < MemoryLiveBlockShards.Count; i++)
            {
                ref var shard = ref registry->LiveBlocks[i];
                shard.Lock.Enter();
                _ = shard.RemoveAll(id);
                shard.Lock.Exit();
            }

            Volatile.Write(ref state->TrackedCount, 0);
        }

        registry->Lock.Enter();
        state->IsAlive = 0;
        registry->AllocatorIds.Give(id);
        registry->Lock.Exit();
    }

    public static int GetHighestAllocatorId()
    {
        return Volatile.Read(ref Registry->AllocatorIds.Next) - 1;
    }

    public static int GetCallSite(ReadOnlySpan<byte> file, int line)
    {
        return Registry->CallSites.Get(file, line);
    }

    public static bool TryFindCallSite(
        int id,
        out ReadOnlySpan<byte> file,
        out int line)
    {
        return Registry->CallSites.TryFind(id, out file, out line);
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
        var registry = Registry;
        if (Volatile.Read(ref registry->Allocators[allocatorId].TrackedCount) == 0)
        {
            return 0;
        }

        var count = 0;
        for (var i = 0; i < MemoryLiveBlockShards.Count; i++)
        {
            ref var shard = ref registry->LiveBlocks[i];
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
        return ref Registry->LiveBlocks[index];
    }

    private static MemoryRegistryState* Create()
    {
        var registry = (MemoryRegistryState*)ReserveMetadata((nuint)sizeof(MemoryRegistryState));
        registry->BudgetIds = CreateIdStack(MaximumBudgetCount);
        registry->AllocatorIds = CreateIdStack(MaximumAllocatorCount);
        registry->State = (MemoryState*)ReserveMetadata((nuint)sizeof(MemoryState));
        registry->Budgets = (MemoryBudgetState*)ReserveMetadata((nuint)(sizeof(MemoryBudgetState) * MaximumBudgetCount));
        registry->Allocators = (MemoryAllocatorState*)ReserveMetadata((nuint)(sizeof(MemoryAllocatorState) * MaximumAllocatorCount));
        registry->CallSites.Initialize(ReserveMetadata(MemoryCallSites.GetSize()));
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
        var address = (byte*)NativeMemory.AllocZeroed(size);
        if (address == null)
        {
            Environment.FailFast(NoMemoryForRecords);
        }

        return address;
    }
}
