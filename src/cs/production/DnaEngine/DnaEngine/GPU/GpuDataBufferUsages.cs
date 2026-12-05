// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     What a <see cref="GpuDataBuffer" /> is used for.
/// </summary>
[PublicAPI]
[Flags]
public enum GpuDataBufferUsages
{
    /// <summary>
    ///     Nothing.
    /// </summary>
    None = 0,

    /// <summary>
    ///     Vertices, with <see cref="GpuRenderPass.BindVertexBuffer" />.
    /// </summary>
    Vertex = 1 << 0,

    /// <summary>
    ///     Indices of vertices, with <see cref="GpuRenderPass.BindIndexBuffer" />.
    /// </summary>
    Index = 1 << 1,

    /// <summary>
    ///     Data that vertex shaders read, with <see cref="GpuRenderPass.BindVertexStorageBuffer" />.
    /// </summary>
    GraphicsStorageRead = 1 << 2,

    /// <summary>
    ///     Data that compute shaders read, with <see cref="GpuComputePass.BindStorageBuffer" />.
    /// </summary>
    ComputeStorageRead = 1 << 3,

    /// <summary>
    ///     Data that compute shaders change, with <see cref="GpuComputePassParameters.DataBufferWriteBindings" />. They can read it too.
    /// </summary>
    ComputeStorageWrite = 1 << 4,

    /// <summary>
    ///     Draw calls, with <see cref="GpuRenderPass.DrawPrimitivesIndirect" /> and
    ///     <see cref="GpuRenderPass.DrawPrimitivesIndexedIndirect" />.
    /// </summary>
    Indirect = 1 << 5
}
