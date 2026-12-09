// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public struct GpuGraphicsPipelineVertexInputState
{
    public IntPtr VertexBufferDescriptionsArrayPointer;

    public int VertexBufferDescriptionCount;

    public IntPtr VertexAttributesArrayPointer;

    public int VertexAttributeCount;
}
