// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal unsafe struct MemoryRegion
{
    public byte* Start;
    public nuint Size;
    public nuint Used;
}

internal unsafe struct MemorySpan
{
    public byte* Start;
    public nuint Size;
}

[InlineArray(MemoryBudgetState.MaximumRegionCount)]
internal struct MemoryRegions
{
    private MemoryRegion _first;
}

[InlineArray(MemoryBudgetState.MaximumFreeSpanCount)]
internal struct MemorySpans
{
    private MemorySpan _first;
}
