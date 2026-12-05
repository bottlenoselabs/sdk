// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/05-rectangles of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

/// <summary>
///     Draws rectangles that grow and shrink: their sides or all of them, and one or several at a time.
/// </summary>
internal sealed class Rectangles(Game game) : RendererExample(game)
{
    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();

        // From 0 to 2
        var scale = 1 + Swing;
        Renderer.DrawColor = Rgba8U.Red;
        Renderer.RenderRectangle(new RectangleF(100, 100, 100 * scale, 100 * scale));

        // Around the center
        Span<RectangleF> squares = stackalloc RectangleF[3];
        for (var i = 0; i < squares.Length; i++)
        {
            var size = (i + 1) * 50 * scale;
            squares[i] = new RectangleF((Width - size) / 2, (Height - size) / 2, size, size);
        }

        Renderer.DrawColor = new Rgba8U(0, 255, 0, 255);
        Renderer.RenderRectangles(squares);

        Renderer.DrawColor = Rgba8U.Blue;
        Renderer.RenderRectangleFill(new RectangleF(400, 50, 100 * scale, 50 * scale));

        // Stairs at the bottom
        Span<RectangleF> stairs = stackalloc RectangleF[16];
        var stairWidth = (float)Width / stairs.Length;
        for (var i = 0; i < stairs.Length; i++)
        {
            var stairHeight = i * 8;
            stairs[i] = new RectangleF(i * stairWidth, Height - stairHeight, stairWidth, stairHeight);
        }

        Renderer.DrawColor = Rgba8U.White;
        Renderer.RenderRectanglesFill(stairs);
        Renderer.Present();
    }
}
