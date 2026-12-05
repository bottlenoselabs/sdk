// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/14-viewport of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

/// <summary>
///     Draws an image into parts of the window. A viewport changes where (0, 0) is, and cuts off what's outside. It doesn't scale anything.
/// </summary>
internal sealed class Viewport(Game game) : RendererExample(game)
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

        // All of the window
        var rectangle = new RectangleF(0, 0, _texture!.Width, _texture.Height);
        Renderer.ResetViewport();
        Renderer.RenderTexture(_texture, destinationRectangle: rectangle);

        // The bottom right quarter
        Renderer.Viewport = new Rectangle(Width / 2, Height / 2, Width / 2, Height / 2);
        Renderer.RenderTexture(_texture, destinationRectangle: rectangle);

        // A fifth of the width and height, at the bottom left. The image is larger, so it's cut off
        Renderer.Viewport = new Rectangle(0, Height - (Height / 5), Width / 5, Height / 5);
        Renderer.RenderTexture(_texture, destinationRectangle: rectangle);

        // The top of the image is above the viewport, so it's cut off too
        Renderer.Viewport = new Rectangle(100, 200, Width, Height);
        Renderer.RenderTexture(_texture, destinationRectangle: rectangle with { Y = -50 });
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }
}
