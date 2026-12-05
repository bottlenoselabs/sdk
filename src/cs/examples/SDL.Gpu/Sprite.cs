// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Examples.SDL.Gpu;

/// <summary>
///     An image to draw in the window, which is a part of a texture. The examples with sprites and their shaders both have this file.
/// </summary>
/// <param name="Position">Where its top left corner is, in pixels.</param>
/// <param name="Rotation">How far it's turned around that corner, in radians.</param>
/// <param name="Size">Its size in pixels.</param>
/// <param name="TexCoord">Where its top left corner is in the texture.</param>
/// <param name="TexCoordSize">Its size in the texture.</param>
/// <param name="Color">What the texture's colors are multiplied with.</param>
internal readonly record struct Sprite(
    Vector3 Position,
    float Rotation,
    Vector2 Size,
    Vector2 TexCoord,
    Vector2 TexCoordSize,
    Vector4 Color)
{
    /// <summary>
    ///     Gets where one of its corners is in the window, in pixels.
    /// </summary>
    /// <param name="corner">The corner, from (0, 0) for the top left to (1, 1) for the bottom right.</param>
    public Vector3 GetPosition(Vector2 corner)
    {
        var offset = corner * Size;
        var xAxis = new Vector2(MathF.Cos(Rotation), MathF.Sin(Rotation));
        var yAxis = new Vector2(-xAxis.Y, xAxis.X);
        var rotatedOffset = (offset.X * xAxis) + (offset.Y * yAxis);
        return Position + new Vector3(rotatedOffset, 0);
    }

    /// <summary>
    ///     Gets where one of its corners is in the texture.
    /// </summary>
    /// <param name="corner">The corner, from (0, 0) for the top left to (1, 1) for the bottom right.</param>
    public Vector2 GetTexCoord(Vector2 corner)
    {
        return TexCoord + (corner * TexCoordSize);
    }
}
