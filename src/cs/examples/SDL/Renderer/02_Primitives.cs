// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/02-primitives of SDL: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Renderer;

/// <summary>
///     Draws points, lines and rectangles. Each is over what was drawn before it.
/// </summary>
internal sealed class Primitives(Game game) : RendererExample(game)
{
    private readonly Vector2[] _points = new Vector2[500];

    public override bool TryStart()
    {
        for (var i = 0; i < _points.Length; i++)
        {
            _points[i] = new Vector2(100 + (SDL_randf() * 440), 100 + (SDL_randf() * 280));
        }

        return true;
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = new Rgba8U(33, 33, 33, 255);
        Renderer.Clear();

        Renderer.DrawColor = Rgba8U.Blue;
        Renderer.RenderRectangleFill(new RectangleF(100, 100, 440, 280));

        Renderer.DrawColor = Rgba8U.Red;
        Renderer.RenderPoints(_points);

        // Only its sides
        Renderer.DrawColor = new Rgba8U(0, 255, 0, 255);
        Renderer.RenderRectangle(new RectangleF(130, 130, 380, 220));

        Renderer.DrawColor = Rgba8U.Yellow;
        Renderer.RenderLine(0, 0, Width, Height);
        Renderer.RenderLine(0, Height, Width, 0);
        Renderer.Present();
    }
}
