// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Budgets;

internal struct MemoryBudgetState
{
    public const int MaximumRegionCount = 16;
    public const int MaximumFreeSpanCount = 64;

    public int Generation;
    public int IsAlive;
    public int MemoryId;
    public int IsMeasured;
    public Name Name;
    public long Limit;
    public long Committed;
    public long Peak;
    public int IsOver;
    public long OverCount;
    public MemoryLock Lock;
    public nuint RegionSize;
    public int RegionCount;
    public MemoryRegions Regions;
    public int FreeSpanCount;
    public MemorySpans FreeSpans;
}
