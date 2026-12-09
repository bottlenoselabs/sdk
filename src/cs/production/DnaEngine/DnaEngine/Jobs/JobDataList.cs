// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public ref struct JobDataList
{
    private readonly Jobs _jobs;
    private readonly JobSlot _slot;

    internal JobDataList(Jobs jobs, JobSlot slot)
    {
        _jobs = jobs;
        _slot = slot;
    }

    public readonly void Read<T>(ReadOnlyJobData<T> data)
        where T : unmanaged
    {
        if (data.Data != null)
        {
            _jobs.UseData(_slot, data.Data.Use, isWrite: false);
        }
    }

    public readonly void Write<T>(JobData<T>? data)
        where T : unmanaged
    {
        if (data != null)
        {
            _jobs.UseData(_slot, data.Use, isWrite: true);
        }
    }
}
