// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

internal unsafe struct MemoryState
{
    public const int MaximumThreadCount = 256;

    public int Generation;
    public int IsAlive;
    public long Frame;
    public int IsRecordingEvents;
    public int EventCapacity;
    public int ThreadCount;
    public int OverBudgetCount;
    public MemoryThreadState* Threads;
    public MemoryBlock ThreadsBlock;
    public MemoryLock ThreadsLock;
    public long Size;
    public long RecommendedSize;
    public long MinimumSize;
    public int BudgetCount;
    public MemoryStateBudgets Budgets;
    public long FrameSizePerThread;
    public MemoryAllocator Allocator;
    public MemoryAllocator FramesAllocator;
    public MemoryHeap Heap;
    public MemoryFrame FrameAllocator;
}
