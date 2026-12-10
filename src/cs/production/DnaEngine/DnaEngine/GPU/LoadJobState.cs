// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class LoadJobState<T>
    where T : class, IDisposable
{
    private Loaded<T>? _loaded;
    private bool _isTaken;

    public LoadJobState(JobHandle<Loaded<T>> createJob)
    {
        CreateJob = createJob;
    }

    public JobHandle<Loaded<T>> CreateJob { get; }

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
            return loaded.Result == null || loaded.UploadJob.IsDone;
        }
    }

    public T? TakeResult(out string? error)
    {
        if (_isTaken)
        {
            error = "Its result was taken already.";
            if (Checks.IsEnabled)
            {
                Checks.Fail(Checks.Logger, "LoadJob.TakeResult takes the result of a load once, and this one was taken already. Set the LoadJob to default after taking its result.");
            }

            return null;
        }

        _isTaken = true;
        var loaded = _loaded ??= CreateJob.TakeResult();
        if (loaded.Result == null)
        {
            error = loaded.Error ?? "it made nothing";
            return null;
        }

        loaded.UploadJob.Wait();
        error = loaded.UploadJob.Error;
        if (error == null)
        {
            return loaded.Result;
        }

        loaded.Result.Dispose();
        return null;
    }
}
