// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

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

        var rectangle = new RectangleF(0, 0, _texture!.Width, _texture.Height);
        Renderer.ResetViewport();
        Renderer.RenderTexture(_texture, destinationRectangle: rectangle);

        Renderer.Viewport = new Rectangle(Width / 2, Height / 2, Width / 2, Height / 2);
        Renderer.RenderTexture(_texture, destinationRectangle: rectangle);

        Renderer.Viewport = new Rectangle(0, Height - (Height / 5), Width / 5, Height / 5);
        Renderer.RenderTexture(_texture, destinationRectangle: rectangle);

        Renderer.Viewport = new Rectangle(100, 200, Width, Height);
        Renderer.RenderTexture(_texture, destinationRectangle: rectangle with { Y = -50 });
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }
}
