// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct LoadJob<T>
    where T : class, IDisposable
{
    private readonly LoadJobState<T>? _state;

    public LoadJob(JobHandle<Result<Loaded<T>>> createJob)
    {
        _state = createJob.IsValid ? new LoadJobState<T>(createJob) : null;
    }

    public bool IsValid => _state != null;

    public bool IsDone => _state is { IsDone: true };

    public Result<T> TakeResult()
    {
        if (_state != null)
        {
            return _state.TakeResult();
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(Checks.Logger, "LoadJob.TakeResult takes the result of a load that a LoadAsJob method gave, such as GpuDevice.LoadTextureAsJob, not of a default LoadJob.");
        }

        return new Error(ErrorCode.NotSupported, "It's a default LoadJob, which loads nothing.");
    }
}
