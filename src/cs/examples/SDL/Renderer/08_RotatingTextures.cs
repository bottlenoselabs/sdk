// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/08-rotating-textures of SDL: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

/// <summary>
///     Rotates an image around its center. It can be around any other point too.
/// </summary>
internal sealed class RotatingTextures(Game game) : RendererExample(game)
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

        // Once around in two seconds
        var degrees = (float)(Time.TotalSeconds % 2) * 180;
        var (width, height) = (_texture!.Width, _texture.Height);
        var rectangle = new RectangleF((Width - width) / 2, (Height - height) / 2, width, height);
        Renderer.RenderTextureRotated(_texture, null, rectangle, degrees, center: new Vector2(width, height) / 2);
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }
}
