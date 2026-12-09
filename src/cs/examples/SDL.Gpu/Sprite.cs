// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Examples.SDL.Gpu;

internal readonly record struct Sprite(
    Vector3 Position,
    float Rotation,
    Vector2 Size,
    Vector2 TexCoord,
    Vector2 TexCoordSize,
    Vector4 Color)
{
    public Vector3 GetPosition(Vector2 corner)
    {
        var offset = corner * Size;
        var xAxis = new Vector2(MathF.Cos(Rotation), MathF.Sin(Rotation));
        var yAxis = new Vector2(-xAxis.Y, xAxis.X);
        var rotatedOffset = (offset.X * xAxis) + (offset.Y * yAxis);
        return Position + new Vector3(rotatedOffset, 0);
    }

    public Vector2 GetTexCoord(Vector2 corner)
    {
        return TexCoord + (corner * TexCoordSize);
    }
}
