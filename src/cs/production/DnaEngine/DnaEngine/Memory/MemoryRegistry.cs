// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;

namespace bottlenoselabs.DnaEngine;

internal static unsafe class MemoryRegistry
{
    public const int MaximumMemoryCount = 256;
    public const int MaximumBudgetCount = 4096;
    public const int MaximumAllocatorCount = 65536;

    private static readonly Lock Gate = new();
    private static readonly Stack<int> FreeMemoryIds = [];
    private static readonly Stack<int> FreeBudgetIds = [];
    private static readonly Stack<int> FreeAllocatorIds = [];
    private static readonly MemoryManager?[] Memories = new MemoryManager?[MaximumMemoryCount];
    private static readonly Dictionary<nint, int>?[] LiveBlocks = new Dictionary<nint, int>?[MaximumAllocatorCount];
    private static readonly ConcurrentDictionary<(string File, int Line), int> CallSiteIds = [];
    private static readonly List<MemoryCallSite> CallSites = [new MemoryCallSite(string.Empty, 0)];
    private static readonly MemoryInstanceState* InstanceStates = (MemoryInstanceState*)ReserveMetadata(sizeof(MemoryInstanceState) * MaximumMemoryCount);
    private static readonly MemoryBudgetState* BudgetStates = (MemoryBudgetState*)ReserveMetadata(sizeof(MemoryBudgetState) * MaximumBudgetCount);
    private static readonly MemoryAllocatorState* AllocatorStates = (MemoryAllocatorState*)ReserveMetadata(sizeof(MemoryAllocatorState) * MaximumAllocatorCount);

    private static int _nextMemoryId = 1;
    private static int _nextBudgetId = 1;
    private static int _nextAllocatorId = 1;

    public static MemoryInstanceState* GetInstance(int id)
    {
        return InstanceStates + id;
    }

    public static MemoryBudgetState* GetBudget(int id)
    {
        return BudgetStates + id;
    }

    public static MemoryAllocatorState* GetAllocator(int id)
    {
        return AllocatorStates + id;
    }

    public static MemoryManager? FindMemory(int id)
    {
        return Volatile.Read(ref Memories[id]);
    }

    public static bool IsAllocatorAlive(int id, int generation)
    {
        if (id <= 0 || id >= MaximumAllocatorCount)
        {
            return false;
        }

        var state = AllocatorStates + id;
        return state->IsAlive != 0 && state->Generation == generation;
    }

    public static int AddMemory(MemoryManager memory)
    {
        lock (Gate)
        {
            var id = TakeId(FreeMemoryIds, ref _nextMemoryId, MaximumMemoryCount);
            if (id == 0)
            {
                return 0;
            }

            var state = InstanceStates + id;
            var generation = state->Generation + 1;
            *state = default;
            state->Generation = generation;
            state->IsAlive = 1;
            Memories[id] = memory;
            return id;
        }
    }

    public static void RemoveMemory(int id)
    {
        lock (Gate)
        {
            InstanceStates[id].IsAlive = 0;
            Memories[id] = null;
            FreeMemoryIds.Push(id);
        }
    }

    public static int AddBudget()
    {
        lock (Gate)
        {
            var id = TakeId(FreeBudgetIds, ref _nextBudgetId, MaximumBudgetCount);
            if (id == 0)
            {
                return 0;
            }

            var state = BudgetStates + id;
            var generation = state->Generation + 1;
            *state = default;
            state->Generation = generation;
            state->IsAlive = 1;
            return id;
        }
    }

    public static void RemoveBudget(int id)
    {
        lock (Gate)
        {
            BudgetStates[id].IsAlive = 0;
            FreeBudgetIds.Push(id);
        }
    }

    public static int AddAllocator()
    {
        lock (Gate)
        {
            var id = TakeId(FreeAllocatorIds, ref _nextAllocatorId, MaximumAllocatorCount);
            if (id == 0)
            {
                return 0;
            }

            var state = AllocatorStates + id;
            var generation = state->Generation + 1;
            *state = default;
            state->Generation = generation;
            state->IsAlive = 1;
            return id;
        }
    }

    public static void RemoveAllocator(int id)
    {
        lock (Gate)
        {
            AllocatorStates[id].IsAlive = 0;
            LiveBlocks[id] = null;
            FreeAllocatorIds.Push(id);
        }
    }

    public static int GetCallSite(string file, int line)
    {
        if (CallSiteIds.TryGetValue((file, line), out var id))
        {
            return id;
        }

        lock (Gate)
        {
            if (CallSiteIds.TryGetValue((file, line), out id))
            {
                return id;
            }

            id = CallSites.Count;
            CallSites.Add(new MemoryCallSite(file, line));
            CallSiteIds[(file, line)] = id;
            return id;
        }
    }

    public static MemoryCallSite FindCallSite(int id)
    {
        lock (Gate)
        {
            return id > 0 && id < CallSites.Count ? CallSites[id] : default;
        }
    }

    public static Dictionary<nint, int> GetLiveBlocks(int allocatorId)
    {
        var blocks = Volatile.Read(ref LiveBlocks[allocatorId]);
        if (blocks != null)
        {
            return blocks;
        }

        lock (Gate)
        {
            return LiveBlocks[allocatorId] ??= [];
        }
    }

    public static Dictionary<nint, int>? FindLiveBlocks(int allocatorId)
    {
        return Volatile.Read(ref LiveBlocks[allocatorId]);
    }

    public static int GetHighestAllocatorId()
    {
        return Volatile.Read(ref _nextAllocatorId) - 1;
    }

    private static int TakeId(
        Stack<int> free,
        ref int next,
        int maximum)
    {
        if (free.TryPop(out var id))
        {
            return id;
        }

        return next < maximum ? next++ : 0;
    }

    private static byte* ReserveMetadata(int size)
    {
        var pageSize = MemoryPages.RoundUp((nuint)size);
        var address = MemoryPages.Reserve(pageSize);
        if (address == null || !MemoryPages.Commit(address, pageSize))
        {
            Environment.FailFast("The engine couldn't reserve memory for its memory module's own records.");
        }

        return address;
    }
}
