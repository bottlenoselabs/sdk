// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/19-affine-textures of SDL: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

/// <summary>
///     Draws a cube that rotates, with an image on each side. An affine texture has three of its corners at any positions, so it can be slanted.
///     This has no perspective: sides that are farther away aren't smaller.
/// </summary>
internal sealed class AffineTextures(Game game) : RendererExample(game)
{
    private static readonly Vector3 RotationAxis = Vector3.Normalize(new Vector3(3, 4, 5));

    private Texture? _texture;

    public override bool TryStart()
    {
        return TryLoadTexture("Images/sample.png", out _texture);
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = new Rgba8U(66, 135, 245, 255);
        Renderer.Clear();

        // Once around in two seconds
        var angle = (float)(Time.TotalSeconds % 2) * MathF.PI;
        var rotation = Matrix4x4.CreateFromAxisAngle(RotationAxis, angle);

        // Along the cube's edges. The cube fits into the window in all directions
        var size = Height / MathF.Sqrt(3);
        var x = Vector3.TransformNormal(Vector3.UnitX, rotation) * size;
        var y = Vector3.TransformNormal(Vector3.UnitY, rotation) * size;
        var z = Vector3.TransformNormal(Vector3.UnitZ, rotation) * size;
        DrawVisibleSide(x, y, z);
        DrawVisibleSide(y, z, x);
        DrawVisibleSide(z, x, y);
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }

    // Of the two sides at the ends of an edge, only the one that's closer is visible
    private void DrawVisibleSide(
        Vector3 edge,
        Vector3 right,
        Vector3 down)
    {
        if (edge.Z < 0)
        {
            (edge, right, down) = (-edge, -down, -right);
        }

        var topLeft = (edge - right - down) / 2;
        Renderer.RenderTextureAffine(_texture!, GetPosition(topLeft), GetPosition(topLeft + right), GetPosition(topLeft + down));
    }

    // The cube's center is in the center of the window
    private static Vector2 GetPosition(Vector3 position)
    {
        return new Vector2((Width / 2) + position.X, (Height / 2) + position.Y);
    }
}
