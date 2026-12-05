// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu;

/// <summary>
///     A vertex with a position in a texture, and a color that the texture is multiplied with. <c>ComputeSpriteBatch.shader.cs</c> writes
///     these: change its <c>Vertex</c> too.
/// </summary>
[GpuVertex]
internal partial struct VertexPositionTextureColor(
    Vector4 position,
    Vector2 texCoord,
    Vector4 color)
{
    public Vector4 Position = position;
    public Vector2 TexCoord = texCoord;
    public Vector4 Color = color;
}
