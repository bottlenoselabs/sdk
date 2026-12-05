// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A vertex type: describes its own layout for the per-vertex stage of a graphics pipeline. Add
///     <see cref="GpuVertexAttribute" /> to a <c>partial</c> struct to have it implemented at compile time.
/// </summary>
[PublicAPI]
public interface IGpuVertex
{
    /// <summary>
    ///     Gets the vertex elements: one per field, with its shader location, format and offset in bytes.
    /// </summary>
    static abstract ReadOnlySpan<GpuVertexElement> VertexElements { get; }
}
