// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuGraphicsShader : GpuResource<SDL_GPUShader>
{
    public GpuShaderFormats Format { get; private set; }

    public GpuGraphicsShaderStage Stage { get; private set; }

    public string? AssetName { get; }

    internal int[] UniformSizes { get; private set; }

    internal GpuGraphicsShader(
        GpuDevice device,
        SDL_GPUShader* handle,
        GpuShaderFormats format,
        GpuGraphicsShaderStage stage,
        string? assetName = null,
        int[]? uniformSizes = null)
        : base(device, handle)
    {
        Format = format;
        Stage = stage;
        AssetName = assetName;
        UniformSizes = uniformSizes ?? [];
    }

    internal void ReplaceHandle(SDL_GPUShader* handle, int[] uniformSizes)
    {
        SDL_ReleaseGPUShader(Device.HandleTyped, HandleTyped);
        HandleTyped = handle;
        Handle = (IntPtr)handle;
        UniformSizes = uniformSizes;
    }

    protected override void Dispose(bool isDisposing)
    {
        Device.UntrackAsset(this);
        SDL_ReleaseGPUShader(Device.HandleTyped, HandleTyped);
        base.Dispose(isDisposing);
    }
}
