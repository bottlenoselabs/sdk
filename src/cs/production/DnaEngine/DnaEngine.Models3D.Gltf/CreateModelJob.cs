// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal readonly struct CreateModelJob : IJob<Loaded<GpuModel>>
{
    private readonly GpuDevice _device;
    private readonly string _path;
    private readonly JobHandle<GpuModelRead> _readJob;

    public CreateModelJob(
        GpuDevice device,
        string path,
        JobHandle<GpuModelRead> readJob)
    {
        _device = device;
        _path = path;
        _readJob = readJob;
    }

    public Loaded<GpuModel> Execute()
    {
        return GpuModelLoader.Create(_device, _path, _readJob.TakeResult());
    }

    void IJob<Loaded<GpuModel>>.ListJobData(ref JobDataList list)
    {
    }
}
