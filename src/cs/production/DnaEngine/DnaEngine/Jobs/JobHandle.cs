// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct JobHandle
{
    internal JobHandle(
        Jobs jobs,
        int slot,
        int version)
    {
        Jobs = jobs;
        Slot = slot;
        Version = version;
    }

    public bool IsValid => Slot != 0;

    public bool IsDone => Jobs != null && Jobs.IsDone(this);

    internal Jobs? Jobs { get; }

    internal int Slot { get; }

    internal int Version { get; }

    public void Wait()
    {
        Jobs?.Wait(this);
    }
}

[PublicAPI]
public readonly record struct JobHandle<TResult>
{
    internal JobHandle(
        JobHandle job,
        int resultIndex,
        int resultVersion)
    {
        Job = job;
        ResultIndex = resultIndex;
        ResultVersion = resultVersion;
    }

    public bool IsValid => Job.IsValid;

    public bool IsDone => Job.IsDone;

    internal JobHandle Job { get; }

    internal int ResultIndex { get; }

    internal int ResultVersion { get; }

    public static implicit operator JobHandle(JobHandle<TResult> handle)
    {
        return handle.Job;
    }

    public JobHandle ToJobHandle()
    {
        return Job;
    }

    public TResult TakeResult()
    {
        if (Job.Jobs is { } jobs)
        {
            return jobs.TakeResult(this);
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(Checks.Logger, "JobHandle.TakeResult takes the result of a job that Schedule gave, not of a default JobHandle.");
        }

        return default!;
    }
}
