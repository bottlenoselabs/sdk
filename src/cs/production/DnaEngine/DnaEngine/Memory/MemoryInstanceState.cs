// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal unsafe struct MemoryInstanceState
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
}

internal unsafe struct MemoryThreadState
{
    public int ManagedThreadId;
    public int SingleFrameStackId;
    public int EvenFrameStackId;
    public int OddFrameStackId;
    public long EventCount;
    public MemoryEvent* Events;
}
