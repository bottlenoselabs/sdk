// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public record struct GpuGraphicsPipelineVertexBufferDescription
{
    public int Slot;

    public int Pitch;

    public GpuGraphicsPipelineVertexInputRate InputRate;

    public int InstanceStepRate;
}
