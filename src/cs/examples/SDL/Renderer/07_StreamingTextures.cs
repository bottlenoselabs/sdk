// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

internal sealed class StreamingTextures(Game game) : RendererExample(game)
{
    private const int Size = 150;

    private Texture? _texture;

    public override bool TryStart()
    {
        return Renderer.CreateTexture(Size, Size, TextureAccess.Streaming).TryGetValue(out _texture);
    }

    public override void OnDraw()
    {
        if (_texture!.Lock().TryGetValue(out var pixels))
        {
            using (pixels)
            {
                const int StripHeight = Size / 10;
                var stripY = (int)((Size - StripHeight) * (Swing + 1) / 2);
                pixels.Surface.Fill(Rgba8U.Black);
                pixels.Surface.FillRectangle(new Rectangle(0, stripY, Size, StripHeight), new Rgba8U(0, 255, 0, 255));
            }
        }

        Renderer.DrawColor = new Rgba8U(66, 66, 66, 255);
        Renderer.Clear();
        Renderer.RenderTexture(_texture, destinationRectangle: new RectangleF((Width - Size) / 2, (Height - Size) / 2, Size, Size));
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }
}
