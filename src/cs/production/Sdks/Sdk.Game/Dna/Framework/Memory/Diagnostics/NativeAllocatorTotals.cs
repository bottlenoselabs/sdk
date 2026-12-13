// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Diagnostics;

internal struct NativeAllocatorTotals
{
    public long AllocatedBytes;
    public long PeakBytes;
    public long CommittedBytes;
    public long AllocationCount;
    public long FreeCount;
    public long ResetCount;
    public long LiveCount;

    public void Add(int id)
    {
        if (id == 0)
        {
            return;
        }

        ref var state = ref MemoryRegistry.GetAllocator(id);
        AllocatedBytes += Volatile.Read(ref state.AllocatedBytes);
        PeakBytes += Volatile.Read(ref state.PeakBytes);
        CommittedBytes += Volatile.Read(ref state.CommittedBytes);
        AllocationCount += Volatile.Read(ref state.AllocationCount);
        FreeCount += Volatile.Read(ref state.FreeCount);
        ResetCount += Volatile.Read(ref state.ResetCount);
        LiveCount += Volatile.Read(ref state.LiveCount);
    }
}
