// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu;

/// <summary>
///     A vertex with a position in a texture, which goes from (0, 0) at its top left to (1, 1) at its bottom right.
/// </summary>
[GpuVertex]
internal partial struct VertexPositionTexture(Vector3 position, Vector2 texCoord)
{
    public Vector3 Position = position;
    public Vector2 TexCoord = texCoord;
}
