// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal unsafe struct MemoryAllocatorState
{
    public int Generation;
    public int IsAlive;
    public MemoryAllocatorKind Kind;
    public int MemoryId;
    public int BudgetId;
    public int ParentId;
    public Name Name;
    public MemoryLock Lock;
    public long AllocatedBytes;
    public long PeakBytes;
    public long CommittedBytes;
    public long AllocationCount;
    public long FreeCount;
    public long ResetCount;
    public long LiveCount;
    public byte* Start;
    public nuint Capacity;
    public nuint Lower;
    public nuint Upper;
    public nuint CommittedLower;
    public nuint CommittedUpper;
    public int BlockSize;
    public int Alignment;
    public nuint SpanSize;
    public byte* FreeList;
    public byte* Next;
    public byte* End;
    public int ChildCount;
    public MemoryChildIds ChildIds;
}

[InlineArray(MaximumCount)]
internal struct MemoryChildIds
{
    public const int MaximumCount = 16;

    private int _first;
}
