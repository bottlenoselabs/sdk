// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

internal sealed class ReadPixels(Game game) : RendererExample(game)
{
    private Texture? _texture;
    private Texture? _copy;

    public override bool TryStart()
    {
        return TryLoadTexture("Images/sample.png", out _texture);
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();

        var degrees = (float)(Time.TotalSeconds % 2) * 180;
        var (width, height) = (_texture!.Width, _texture.Height);
        var rectangle = new RectangleF((Width - width) / 2, (Height - height) / 2, width, height);
        Renderer.RenderTextureRotated(_texture, null, rectangle, degrees);

        DrawBlackAndWhiteCopy();
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
        _copy?.Dispose();
    }

    private void DrawBlackAndWhiteCopy()
    {
        if (!Renderer.ReadPixels().TryGetValue(out var drawn))
        {
            return;
        }

        var pixelsResult = drawn.ConvertTo(PixelFormat.Abgr8888);
        drawn.Dispose();
        if (!pixelsResult.TryGetValue(out var pixels))
        {
            return;
        }

        using (pixels)
        {
            MakeBlackAndWhite(pixels);
            if (_copy == null || _copy.Width != pixels.Width || _copy.Height != pixels.Height)
            {
                _copy?.Dispose();
                if (!Renderer.CreateTexture(pixels.Width, pixels.Height, pixelFormat: PixelFormat.Abgr8888).TryGetValue(out _copy))
                {
                    return;
                }
            }

            _copy.Update(pixels.Pixels, pixels.Pitch);
            Renderer.RenderTexture(_copy, destinationRectangle: new RectangleF(0, 0, Width / 4, Height / 4));
        }
    }

    private static void MakeBlackAndWhite(Surface surface)
    {
        for (var y = 0; y < surface.Height; y++)
        {
            var rowBytes = surface.Pixels.Slice(y * surface.Pitch, surface.Width * 4);
            foreach (ref var pixel in MemoryMarshal.Cast<byte, Rgba8U>(rowBytes))
            {
                var average = (pixel.R + pixel.G + pixel.B) / 3;
                pixel = average switch
                {
                    0 => Rgba8U.Red,
                    > 50 => Rgba8U.White,
                    _ => Rgba8U.Black
                };
            }
        }
    }
}
