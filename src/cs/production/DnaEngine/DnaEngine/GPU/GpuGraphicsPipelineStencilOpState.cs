// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public sealed class GpuGraphicsPipelineStencilOpState
{
    public GpuStencilOp FailOp { get; set; }

    public GpuStencilOp PassOp { get; set; }

    public GpuStencilOp DepthFailOp { get; set; }

    public GpuCompareOp CompareOp { get; set; }

    public void Reset()
    {
        FailOp = GpuStencilOp.Invalid;
        PassOp = GpuStencilOp.Invalid;
        DepthFailOp = GpuStencilOp.Invalid;
        CompareOp = GpuCompareOp.Invalid;
    }
}
