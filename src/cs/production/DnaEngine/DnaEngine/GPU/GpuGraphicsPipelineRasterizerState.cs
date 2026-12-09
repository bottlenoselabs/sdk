// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public sealed class GpuGraphicsPipelineRasterizerState
{
    public GpuGraphicsPipelineFillMode FillMode { get; set; }

    public GpuGraphicsPipelineCullMode CullMode { get; set; }

    public GpuGraphicsPipelineFrontFace FrontFace { get; set; }

    public float DepthBiasConstantFactor { get; set; }

    public float DepthBiasClamp { get; set; }

    public float DepthBiasSlopeFactor { get; set; }

    public bool IsEnabledDepthBias { get; set; }

    public bool IsEnabledDepthClamp { get; set; }

    public void Reset()
    {
        FillMode = GpuGraphicsPipelineFillMode.Fill;
        CullMode = GpuGraphicsPipelineCullMode.None;
        FrontFace = GpuGraphicsPipelineFrontFace.CounterClockwise;
        DepthBiasConstantFactor = 0;
        DepthBiasClamp = 0;
        DepthBiasSlopeFactor = 0;
        IsEnabledDepthBias = false;
        IsEnabledDepthClamp = false;
    }
}
