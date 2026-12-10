// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed class JobPool
{
    private readonly Jobs _jobs;
    private readonly JobPoolKind _kind;

    internal JobPool(Jobs jobs, JobPoolKind kind)
    {
        _jobs = jobs;
        _kind = kind;
    }

    public JobHandle Schedule<TJob>(in TJob job, JobHandle after = default)
        where TJob : struct, IJob
    {
        return _jobs.Schedule(job, after, _kind);
    }

    public JobHandle<TResult> Schedule<TJob, TResult>(in TJob job, JobHandle after = default)
        where TJob : struct, IJob<TResult>
    {
        return _jobs.Schedule<TJob, TResult>(job, after, _kind);
    }

    public JobHandle ScheduleForEach<TJob>(
        in TJob job,
        int count,
        int batchSize,
        JobHandle after = default)
        where TJob : struct, IJobForEach
    {
        return _jobs.ScheduleForEach(job, count, batchSize, after, _kind);
    }
}
