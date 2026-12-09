// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public sealed class GpuGraphicsPipelineColorRenderTargetDescription
{
    public GpuTextureFormat Format { get; set; }

    public GpuGraphicsPipelineBlendState BlendState { get; set; } = new();

    public void Reset()
    {
        Format = GpuTextureFormat.Invalid;
        BlendState.Reset();
    }
}
