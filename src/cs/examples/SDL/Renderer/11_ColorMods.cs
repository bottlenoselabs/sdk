// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

internal sealed class ColorMods(Game game) : RendererExample(game)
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

        var (width, height) = (_texture!.Width, _texture.Height);
        _texture.ColorF = new Rgba32F(0, 0, 1, 1);
        Renderer.RenderTexture(_texture, destinationRectangle: new RectangleF(0, 0, width, height));

        var seconds = (float)Time.TotalSeconds;
        var red = 0.5f + (0.5f * MathF.Sin(seconds));
        var green = 0.5f + (0.5f * MathF.Sin(seconds + (MathF.Tau / 3)));
        var blue = 0.5f + (0.5f * MathF.Sin(seconds + (MathF.Tau * 2 / 3)));
        _texture.ColorF = new Rgba32F(red, green, blue, 1);
        Renderer.RenderTexture(_texture, destinationRectangle: new RectangleF((Width - width) / 2, (Height - height) / 2, width, height));

        _texture.ColorF = new Rgba32F(1, 0, 0, 1);
        Renderer.RenderTexture(_texture, destinationRectangle: new RectangleF(Width - width, Height - height, width, height));
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }
}
