// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A vertex or fragment shader, for creating a <see cref="GpuGraphicsPipeline" />.
/// </summary>
[PublicAPI]
public sealed unsafe class GpuGraphicsShader : GpuResource<SDL_GPUShader>
{
    /// <summary>
    ///     Gets the format of the shader's code.
    /// </summary>
    public GpuShaderFormats Format { get; private set; }

    /// <summary>
    ///     Gets the shader's stage.
    /// </summary>
    public GpuGraphicsShaderStage Stage { get; private set; }

    /// <summary>
    ///     Gets the asset the shader was loaded from with <see cref="GpuDevice.TryLoadGraphicsShader(string, GpuGraphicsShaderStage, out GpuGraphicsShader?)" />,
    ///     such as <c>Shaders/Sprite</c>; otherwise, <c>null</c>. With hot reload, such a shader is reloaded when its asset is
    ///     cooked again, and the pipelines created with it are created again.
    /// </summary>
    public string? AssetName { get; }

    /// <summary>
    ///     Gets the size in bytes of what's in each uniform buffer, by its slot, for a cooked shader; otherwise, it's empty.
    /// </summary>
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

    /// <summary>
    ///     Replaces the shader with a reloaded one. Pipelines created with the old one keep working until they're created again:
    ///     SDL doesn't need a shader after creating a pipeline with it.
    /// </summary>
    internal void ReplaceHandle(SDL_GPUShader* handle, int[] uniformSizes)
    {
        SDL_ReleaseGPUShader(Device.HandleTyped, HandleTyped);
        HandleTyped = handle;
        Handle = (IntPtr)handle;
        UniformSizes = uniformSizes;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        Device.UntrackAsset(this);
        SDL_ReleaseGPUShader(Device.HandleTyped, HandleTyped);
        base.Dispose(isDisposing);
    }
}
