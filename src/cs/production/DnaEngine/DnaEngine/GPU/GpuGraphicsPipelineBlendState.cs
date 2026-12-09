// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public sealed class GpuGraphicsPipelineBlendState
{
    public GpuBlendFactor SourceColorBlendFactor { get; set; }

    public GpuBlendFactor DestinationColorBlendFactor { get; set; }

    public SDL_GPUBlendOp ColorBlendOp { get; set; }

    public GpuBlendFactor SourceAlphaBlendFactor { get; set; }

    public GpuBlendFactor DestinationAlphaBlendFactor { get; set; }

    public SDL_GPUBlendOp AlphaBlendOp { get; set; }

    public SDL_GPUColorComponentFlags ColorWriteMask { get; set; }

    public bool IsEnabledBlend { get; set; }

    public bool IsEnabledColorWriteMask;

    public void Reset()
    {
        SourceColorBlendFactor = GpuBlendFactor.Invalid;
        DestinationColorBlendFactor = GpuBlendFactor.Invalid;
        ColorBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_INVALID;
        SourceAlphaBlendFactor = GpuBlendFactor.Invalid;
        DestinationAlphaBlendFactor = GpuBlendFactor.Invalid;
        AlphaBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_INVALID;
        ColorWriteMask = 0;
        IsEnabledBlend = false;
        IsEnabledColorWriteMask = false;
    }
}
