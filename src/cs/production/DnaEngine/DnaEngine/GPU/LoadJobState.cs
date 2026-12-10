// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class LoadJobState<T>
    where T : class, IDisposable
{
    private Result<Loaded<T>>? _loaded;
    private bool _isTaken;

    public LoadJobState(JobHandle<Result<Loaded<T>>> createJob)
    {
        CreateJob = createJob;
    }

    public JobHandle<Result<Loaded<T>>> CreateJob { get; }

    public bool IsDone
    {
        get
        {
            if (_loaded == null)
            {
                if (!CreateJob.IsDone)
                {
                    return false;
                }

                _loaded = CreateJob.TakeResult();
            }

            var loaded = _loaded.Value;
            return !loaded.TryGetValue(out var value) || value.UploadJob.IsDone;
        }
    }

    public Result<T> TakeResult()
    {
        if (_isTaken)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail(Checks.Logger, "LoadJob.TakeResult takes the result of a load once, and this one was taken already. Set the LoadJob to default after taking its result.");
            }

            return new Error(ErrorCode.NotSupported, "Its result was taken already.");
        }

        _isTaken = true;
        var loaded = _loaded ??= CreateJob.TakeResult();
        if (!loaded.TryGetValue(out var value))
        {
            return loaded.Error;
        }

        var uploaded = value.UploadJob.Wait();
        if (!uploaded.IsError)
        {
            return value.Value;
        }

        value.Value.Dispose();
        return uploaded.Error;
    }
}
