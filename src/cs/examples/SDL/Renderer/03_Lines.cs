// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/03-lines of SDL: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Renderer;

/// <summary>
///     Draws lines: one at a time, and several that are connected.
/// </summary>
internal sealed class Lines(Game game) : RendererExample(game)
{
    // Position (0, 0) is the top left, and larger numbers are to the right and down
    private static readonly Vector2[] TreePoints =
    [
        new(100, 354), new(220, 230), new(140, 230), new(320, 100), new(500, 230),
        new(420, 230), new(540, 354), new(400, 354), new(100, 354)
    ];

    public override void OnDraw()
    {
        Renderer.DrawColor = new Rgba8U(100, 100, 100, 255);
        Renderer.Clear();

        // The trunk
        Renderer.DrawColor = new Rgba8U(127, 49, 32, 255);
        Renderer.RenderLine(240, 450, 400, 450);
        Renderer.RenderLine(240, 356, 400, 356);
        Renderer.RenderLine(240, 356, 240, 450);
        Renderer.RenderLine(400, 356, 400, 450);

        Renderer.DrawColor = new Rgba8U(0, 255, 0, 255);
        Renderer.RenderLines(TreePoints);

        // The star at the top: lines from its center in all directions, with other colors in each frame
        const float Radius = 30;
        var center = new Vector2(320, 80);
        for (var degrees = 0; degrees < 360; degrees++)
        {
            var (sin, cos) = MathF.SinCos(float.DegreesToRadians(degrees));
            var end = center + (new Vector2(cos, sin) * Radius);
            Renderer.DrawColor = new Rgba8U((byte)SDL_rand(256), (byte)SDL_rand(256), (byte)SDL_rand(256), 255);
            Renderer.RenderLine(center.X, center.Y, end.X, end.Y);
        }

        Renderer.Present();
    }
}
