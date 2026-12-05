// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     One draw call with indices in a buffer, for
///     <see cref="GpuRenderPass.DrawPrimitivesIndexedIndirect" />. A compute shader can write these too.
/// </summary>
[PublicAPI]
public record struct GpuIndexedIndirectDrawCommand
{
    /// <summary>
    ///     The number of indices to draw per instance.
    /// </summary>
    public int IndexCount;

    /// <summary>
    ///     The number of instances to draw.
    /// </summary>
    public int InstanceCount;

    /// <summary>
    ///     The starting index within the index buffer.
    /// </summary>
    public int FirstIndex;

    /// <summary>
    ///     The value added to vertex indexing before indexing into the vertex buffer.
    /// </summary>
    public int VertexOffset;

    /// <summary>
    ///     The identifier of the first instance to draw.
    /// </summary>
    public int FirstInstanceId;
}
