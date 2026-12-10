// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal readonly struct CreateTextureJob : IJob<Result<Loaded<GpuTexture>>>
{
    private readonly GpuDevice _device;
    private readonly string _name;
    private readonly JobHandle<Result<CookedTexture>> _readJob;

    public CreateTextureJob(
        GpuDevice device,
        string name,
        JobHandle<Result<CookedTexture>> readJob)
    {
        _device = device;
        _name = name;
        _readJob = readJob;
    }

    public Result<Loaded<GpuTexture>> Execute()
    {
        return _device.CreateLoadedTexture(_name, _readJob);
    }

    void IJob<Result<Loaded<GpuTexture>>>.ListJobData(ref JobDataList list)
    {
    }
}
