// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A compute shader. SDL calls it a compute pipeline, since the shader and the pipeline are the same object.
/// </summary>
[PublicAPI]
public sealed unsafe class GpuComputeShader : GpuResource<SDL_GPUComputePipeline>
{
    /// <summary>
    ///     Gets the asset the shader was loaded from with <see cref="GpuDevice.TryLoadComputeShader(string, out GpuComputeShader?)" />,
    ///     such as <c>Shaders/Particles</c>; otherwise, <c>null</c>. With hot reload, such a shader is reloaded when its asset
    ///     is cooked again.
    /// </summary>
    public string? AssetName { get; }

    /// <summary>
    ///     Gets the size in bytes of what's in each uniform buffer, by its slot. Empty for a shader that isn't cooked.
    /// </summary>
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

    /// <summary>
    ///     Replaces the shader with a reloaded one. SDL keeps the old one until the GPU no longer uses it.
    /// </summary>
    internal void ReplaceHandle(SDL_GPUComputePipeline* handle, int[] uniformSizes)
    {
        SDL_ReleaseGPUComputePipeline(Device.HandleTyped, HandleTyped);
        HandleTyped = handle;
        Handle = (IntPtr)handle;
        UniformSizes = uniformSizes;
        IsUniformSizeErrorLogged = false;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        Device.UntrackAsset(this);
        SDL_ReleaseGPUComputePipeline(Device.HandleTyped, HandleTyped);
        base.Dispose(isDisposing);
    }
}
