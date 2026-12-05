// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/09-scaling-textures of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

/// <summary>
///     Draws an image larger and smaller than it is.
/// </summary>
internal sealed class ScalingTextures(Game game) : RendererExample(game)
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

        // From nothing to twice its size
        var scale = 1 + Swing;
        var (width, height) = (_texture!.Width * scale, _texture.Height * scale);
        Renderer.RenderTexture(_texture, destinationRectangle: new RectangleF((Width - width) / 2, (Height - height) / 2, width, height));
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }
}
