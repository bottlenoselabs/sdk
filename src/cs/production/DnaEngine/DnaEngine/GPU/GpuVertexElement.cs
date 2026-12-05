// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     One element of a vertex, such as its position or its color: where the per-vertex stage of a graphics pipeline reads it
///     from, and how.
/// </summary>
/// <param name="Location">The shader input location, such as <c>TEXCOORD0</c> for location 0 in HLSL.</param>
/// <param name="Format">The element's format.</param>
/// <param name="Offset">The element's offset, in bytes, from the start of the vertex.</param>
[PublicAPI]
public readonly record struct GpuVertexElement(
    int Location,
    GpuVertexElementFormat Format,
    int Offset);
