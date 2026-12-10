// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class JobResultStore<TJob, TResult> : JobStore<TJob>
    where TJob : struct, IJob<TResult>
{
    public JobResults<TResult>? Results { get; set; }

    public override void Run(
        Jobs jobs,
        JobSlot slot,
        int participant)
    {
        var job = Items[slot.StoreIndex];
        try
        {
            Results!.Set(slot.ResultIndex, job.Execute());
        }
        catch (Exception exception) when (jobs.Fail(slot, exception))
        {
        }

        jobs.Complete(slot);
    }

    public override void ListJobData(int index, ref JobDataList list)
    {
        Items[index].ListJobData(ref list);
    }
}
