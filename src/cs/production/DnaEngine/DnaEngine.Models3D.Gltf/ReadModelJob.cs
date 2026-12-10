// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal readonly struct ReadModelJob : IJob<GpuModelRead>
{
    private readonly Assets _assets;
    private readonly string _path;
    private readonly GpuTextureFormatSupport _formats;

    public ReadModelJob(
        Assets assets,
        string path,
        GpuTextureFormatSupport formats)
    {
        _assets = assets;
        _path = path;
        _formats = formats;
    }

    public GpuModelRead Execute()
    {
        return GpuModelLoader.Read(_assets, _path, _formats);
    }

    void IJob<GpuModelRead>.ListJobData(ref JobDataList list)
    {
    }
}
