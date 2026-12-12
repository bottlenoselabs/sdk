// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class JobForEachStore<TJob> : JobStore<TJob>
    where TJob : struct, IJobForEach
{
    public override void Run(
        Jobs jobs,
        JobSlot slot,
        int participant)
    {
        var job = Items[slot.StoreIndex];
        var runs = slot.Runs;
        var runCount = slot.RunCount;

        var firstRun = participant % runCount;
        for (var i = 0; i < runCount; i++)
        {
            ref var run = ref runs[(firstRun + i) % runCount];
            while (true)
            {
                var batch = Interlocked.Increment(ref run.Next) - 1;
                if (batch >= run.End)
                {
                    break;
                }

                var start = batch * slot.BatchSize;
                var end = (int)Math.Min((long)start + slot.BatchSize, slot.Count);
                if (slot.ListCount != 0)
                {
                    jobs.BeginBatch(slot, participant);
                }

                try
                {
                    for (var index = start; index < end; index++)
                    {
                        job.Execute(index);
                    }
                }
                catch (Exception exception) when (jobs.Fail(slot, exception))
                {
                }

                if (slot.ListCount != 0)
                {
                    jobs.EndBatch(slot, participant, batch);
                }

                if (Interlocked.Decrement(ref slot.RemainingBatches) == 0)
                {
                    jobs.Complete(slot);
                }
            }
        }
    }

    public override void ListJobData(int index, ref JobDataList list)
    {
        Items[index].ListJobData(ref list);
    }
}
