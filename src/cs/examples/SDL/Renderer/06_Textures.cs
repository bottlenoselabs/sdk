// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/06-textures of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

/// <summary>
///     Draws an image three times. The texture is on the GPU once, and can be drawn as often as you like.
/// </summary>
internal sealed class Textures(Game game) : RendererExample(game)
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

        // At the top left, in the center and at the bottom right
        var (width, height) = (_texture!.Width, _texture.Height);
        var offset = 100 * Swing;
        Renderer.RenderTexture(_texture, destinationRectangle: new RectangleF(offset, 0, width, height));
        Renderer.RenderTexture(_texture, destinationRectangle: new RectangleF((Width - width) / 2, (Height - height) / 2, width, height));
        Renderer.RenderTexture(_texture, destinationRectangle: new RectangleF(Width - width - offset, Height - height, width, height));
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }
}
