// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     One draw call in a buffer, for
///     <see cref="GpuRenderPass.DrawPrimitivesIndirect" />. A compute shader can write these too.
/// </summary>
[PublicAPI]
public record struct GpuIndirectDrawCommand
{
    /// <summary>
    ///     The number of vertices to draw.
    /// </summary>
    public int VertexCount;

    /// <summary>
    ///     The number of instances to draw.
    /// </summary>
    public int InstanceCount;

    /// <summary>
    ///     The index of the first vertex to draw.
    /// </summary>
    public int FirstVertexIndex;

    /// <summary>
    ///     The identifier of the first instance to draw.
    /// </summary>
    public int FirstInstanceId;
}
