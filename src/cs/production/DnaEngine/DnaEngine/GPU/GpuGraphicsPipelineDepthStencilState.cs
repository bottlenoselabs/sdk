// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public sealed class GpuGraphicsPipelineDepthStencilState
{
    public GpuCompareOp CompareOp { get; set; }

    public GpuGraphicsPipelineStencilOpState BackStencilState { get; set; } = new();

    public GpuGraphicsPipelineStencilOpState FrontStencilState { get; set; } = new();

    public byte ReadMask { get; set; }

    public byte WriteMask { get; set; }

    public bool IsEnabledDepthTest { get; set; }

    public bool IsEnabledDepthWrite { get; set; }

    public bool IsEnabledStencilTest { get; set; }

    public void Reset()
    {
        CompareOp = GpuCompareOp.Invalid;
        BackStencilState.Reset();
        FrontStencilState.Reset();
        ReadMask = 0;
        WriteMask = 0;
        IsEnabledDepthTest = false;
        IsEnabledDepthWrite = false;
        IsEnabledStencilTest = false;
    }
}
