// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuComputeShader : GpuResource<SDL_GPUComputePipeline>
{
    public string? AssetName { get; }

    internal int[] UniformSizes { get; private set; }

    internal bool IsUniformSizeErrorLogged { get; set; }

    internal GpuComputeShader(
        GpuDevice device,
        SDL_GPUComputePipeline* handle,
        string? assetName = null,
        int[]? uniformSizes = null)
        : base(device, handle)
    {
        AssetName = assetName;
        UniformSizes = uniformSizes ?? [];
    }

    internal void ReplaceHandle(SDL_GPUComputePipeline* handle, int[] uniformSizes)
    {
        SDL_ReleaseGPUComputePipeline(Device.HandleTyped, HandleTyped);
        HandleTyped = handle;
        Handle = (IntPtr)handle;
        UniformSizes = uniformSizes;
        IsUniformSizeErrorLogged = false;
    }

    protected override void Dispose(bool isDisposing)
    {
        Device.UntrackAsset(this);
        SDL_ReleaseGPUComputePipeline(Device.HandleTyped, HandleTyped);
        base.Dispose(isDisposing);
    }
}
