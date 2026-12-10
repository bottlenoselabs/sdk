// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal readonly struct ReadTextureJob : IJob<Result<CookedTexture>>
{
    private readonly Assets _assets;
    private readonly string _name;
    private readonly GpuTextureFormatSupport _formats;

    public ReadTextureJob(
        Assets assets,
        string name,
        GpuTextureFormatSupport formats)
    {
        _assets = assets;
        _name = name;
        _formats = formats;
    }

    public Result<CookedTexture> Execute()
    {
        return GpuDevice.ReadTexture(_assets, _name, _formats);
    }

    void IJob<Result<CookedTexture>>.ListJobData(ref JobDataList list)
    {
    }
}
