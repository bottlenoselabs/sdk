// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/10-geometry of SDL: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

/// <summary>
///     Draws triangles, with a color at each corner or with a part of an image.
/// </summary>
internal sealed class Geometry(Game game) : RendererExample(game)
{
    private Texture? _texture;

    public override bool TryStart()
    {
        return TryLoadTexture("Images/sample.png", out _texture);
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();

        // The colors between the corners are mixed
        var size = 200 * (1 + Swing);
        ReadOnlySpan<Vertex2D> colorTriangle =
        [
            new(new Vector2(Width, Height - size) / 2, new Rgba32F(1, 0, 0, 1)),
            new(new Vector2(Width + size, Height + size) / 2, new Rgba32F(0, 1, 0, 1)),
            new(new Vector2(Width - size, Height + size) / 2, new Rgba32F(0, 0, 1, 1))
        ];
        Renderer.RenderGeometry(colorTriangle);

        // Texture coordinates say which part of the image is at a corner. They go from 0 to 1
        ReadOnlySpan<Vertex2D> textureTriangle =
        [
            new(new Vector2(10, 10), Rgba32F.White, new Vector2(0, 0)),
            new(new Vector2(150, 10), Rgba32F.White, new Vector2(1, 0)),
            new(new Vector2(10, 150), Rgba32F.White, new Vector2(0, 1))
        ];
        Renderer.RenderGeometry(textureTriangle, texture: _texture);

        // All of the image is two triangles, which share two corners. The indices say which corners each triangle has
        ReadOnlySpan<Vertex2D> square =
        [
            new(new Vector2(460, 10), Rgba32F.White, new Vector2(0, 0)),
            new(new Vector2(600, 10), Rgba32F.White, new Vector2(1, 0)),
            new(new Vector2(460, 150), Rgba32F.White, new Vector2(0, 1)),
            new(new Vector2(600, 150), Rgba32F.White, new Vector2(1, 1))
        ];
        Renderer.RenderGeometry(square, [0, 1, 2, 1, 2, 3], _texture);
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }
}
