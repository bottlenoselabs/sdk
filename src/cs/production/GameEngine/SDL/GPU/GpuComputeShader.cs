// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL;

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

    internal GpuComputeShader(
        GpuDevice device,
        SDL_GPUComputePipeline* handle,
        string? assetName = null)
        : base(device, handle)
    {
        AssetName = assetName;
    }

    /// <summary>
    ///     Replaces the shader with a reloaded one. SDL keeps the old one until the GPU no longer uses it.
    /// </summary>
    internal void ReplaceHandle(SDL_GPUComputePipeline* handle)
    {
        SDL_ReleaseGPUComputePipeline(Device.HandleTyped, HandleTyped);
        HandleTyped = handle;
        Handle = (IntPtr)handle;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        Device.UntrackAsset(this);
        SDL_ReleaseGPUComputePipeline(Device.HandleTyped, HandleTyped);
        base.Dispose(isDisposing);
    }
}
