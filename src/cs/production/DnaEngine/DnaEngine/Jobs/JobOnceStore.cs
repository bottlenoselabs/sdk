// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class JobOnceStore<TJob> : JobStore<TJob>
    where TJob : struct, IJob
{
    public override void Run(
        Jobs jobs,
        JobSlot slot,
        int participant)
    {
        var job = Items[slot.StoreIndex];
        if (slot.ListCount != 0)
        {
            jobs.BeginBatch(slot, participant);
        }

        try
        {
            job.Execute();
        }
        catch (Exception exception) when (jobs.Fail(slot, exception))
        {
        }

        if (slot.ListCount != 0)
        {
            jobs.EndBatch(slot, participant, batch: 0);
        }

        jobs.Complete(slot);
    }

    public override void ListJobData(int index, ref JobDataList list)
    {
        Items[index].ListJobData(ref list);
    }
}
