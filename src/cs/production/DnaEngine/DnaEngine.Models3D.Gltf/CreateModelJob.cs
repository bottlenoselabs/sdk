// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal readonly struct CreateModelJob : IJob<Result<Loaded<GpuModel>>>
{
    private readonly GpuDevice _device;
    private readonly string _path;
    private readonly JobHandle<Result<GpuModelSource>> _readJob;

    public CreateModelJob(
        GpuDevice device,
        string path,
        JobHandle<Result<GpuModelSource>> readJob)
    {
        _device = device;
        _path = path;
        _readJob = readJob;
    }

    public Result<Loaded<GpuModel>> Execute()
    {
        return GpuModelLoader.Create(_device, _path, _readJob.TakeResult());
    }

    void IJob<Result<Loaded<GpuModel>>>.ListJobData(ref JobDataList list)
    {
    }
}
