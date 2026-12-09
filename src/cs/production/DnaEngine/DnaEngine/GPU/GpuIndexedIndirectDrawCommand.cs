// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct GpuIndexedIndirectDrawCommand
{
    public int IndexCount;

    public int InstanceCount;

    public int FirstIndex;

    public int VertexOffset;

    public int FirstInstanceId;
}
