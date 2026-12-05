// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A graphics pipeline: shaders, vertex layout and render state, for drawing in a <see cref="GpuRenderPass" />.
/// </summary>
/// <remarks>
///     With hot reload, when <see cref="VertexShader" /> or <see cref="FragmentShader" /> was loaded from an asset and the asset is
///     cooked again, the pipeline is created again with the reloaded shaders. This object stays the same, so code that holds it
///     draws with the new shaders from the next frame.
/// </remarks>
[PublicAPI]
public sealed unsafe class GpuGraphicsPipeline : GpuResource<SDL_GPUGraphicsPipeline>
{
    private readonly GpuGraphicsPipelineDescription _description;

    /// <summary>
    ///     Gets the vertex shader the pipeline was created with.
    /// </summary>
    public GpuGraphicsShader VertexShader { get; }

    /// <summary>
    ///     Gets the fragment shader the pipeline was created with.
    /// </summary>
    public GpuGraphicsShader FragmentShader { get; }

    /// <summary>
    ///     Gets or sets a value indicating whether <see cref="GpuDevice" /> logged that the uniform data has the wrong size.
    /// </summary>
    internal bool IsUniformSizeErrorLogged { get; set; }

    internal GpuGraphicsPipeline(
        GpuDevice device,
        SDL_GPUGraphicsPipeline* handle,
        GpuGraphicsPipelineDescription description,
        GpuGraphicsShader vertexShader,
        GpuGraphicsShader fragmentShader)
        : base(device, handle)
    {
        _description = description;
        VertexShader = vertexShader;
        FragmentShader = fragmentShader;
    }

    /// <summary>
    ///     Creates the pipeline again with the current shaders. On failure, keeps the old pipeline and returns <c>false</c>.
    /// </summary>
    internal bool TryRebuild()
    {
        var info = _description.WithShaders(VertexShader.HandleTyped, FragmentShader.HandleTyped);
        var handle = SDL_CreateGPUGraphicsPipeline(Device.HandleTyped, &info);
        if (handle == null)
        {
            return false;
        }

        // SDL keeps the old pipeline until the GPU no longer uses it
        SDL_ReleaseGPUGraphicsPipeline(Device.HandleTyped, HandleTyped);
        HandleTyped = handle;
        Handle = (IntPtr)handle;
        IsUniformSizeErrorLogged = false;
        return true;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        Device.UntrackPipeline(this);
        SDL_ReleaseGPUGraphicsPipeline(Device.HandleTyped, HandleTyped);
        _description.Dispose();
        base.Dispose(isDisposing);
    }
}
