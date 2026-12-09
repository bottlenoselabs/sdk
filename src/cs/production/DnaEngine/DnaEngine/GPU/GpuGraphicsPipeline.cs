// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuGraphicsPipeline : GpuResource<SDL_GPUGraphicsPipeline>
{
    private readonly GpuGraphicsPipelineDescription _description;

    public GpuGraphicsShader VertexShader { get; }

    public GpuGraphicsShader FragmentShader { get; }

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

    internal bool TryRebuild()
    {
        var info = _description.WithShaders(VertexShader.HandleTyped, FragmentShader.HandleTyped);
        var handle = SDL_CreateGPUGraphicsPipeline(Device.HandleTyped, &info);
        if (handle == null)
        {
            return false;
        }

        SDL_ReleaseGPUGraphicsPipeline(Device.HandleTyped, HandleTyped);
        HandleTyped = handle;
        Handle = (IntPtr)handle;
        IsUniformSizeErrorLogged = false;
        return true;
    }

    protected override void Dispose(bool isDisposing)
    {
        Device.UntrackPipeline(this);
        SDL_ReleaseGPUGraphicsPipeline(Device.HandleTyped, HandleTyped);
        _description.Dispose();
        base.Dispose(isDisposing);
    }
}
