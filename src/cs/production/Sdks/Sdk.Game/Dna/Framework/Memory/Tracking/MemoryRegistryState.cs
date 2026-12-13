// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

internal unsafe struct MemoryRegistryState
{
    public MemoryLock Lock;
    public MemoryIdStack BudgetIds;
    public MemoryIdStack AllocatorIds;
    public MemoryState* State;
    public MemoryBudgetState* Budgets;
    public MemoryAllocatorState* Allocators;
    public MemoryCallSites CallSites;
    public MemoryLiveBlockShards LiveBlocks;
}
