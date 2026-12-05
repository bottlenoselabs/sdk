// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/renderer/17-read-pixels of SDL: see README.md
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Renderer;

/// <summary>
///     Gets back what was drawn, changes it, and draws it small at the top left. This is slow, so a game shouldn't do it in each frame: the
///     CPU has to wait for the GPU.
/// </summary>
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

        // Once around in two seconds
        var degrees = (float)(Time.TotalSeconds % 2) * 180;
        var (width, height) = (_texture!.Width, _texture.Height);
        var rectangle = new RectangleF((Width - width) / 2, (Height - height) / 2, width, height);
        Renderer.RenderTextureRotated(_texture, null, rectangle, degrees);

        // The renderer chooses the format, so it's converted to the one of Rgba8U: a byte each for red, green, blue and alpha, in this order
        using var drawn = Renderer.ReadPixels();
        using var pixels = drawn.ConvertTo(PixelFormat.Abgr8888);
        MakeBlackAndWhite(pixels);

        // It's another size when the window is
        if (_copy == null || _copy.Width != pixels.Width || _copy.Height != pixels.Height)
        {
            _copy?.Dispose();
            _copy = Renderer.CreateTexture(pixels.Width, pixels.Height, pixelFormat: PixelFormat.Abgr8888);
        }

        _copy.Update(pixels.Pixels, pixels.Pitch);
        Renderer.RenderTexture(_copy, destinationRectangle: new RectangleF(0, 0, Width / 4, Height / 4));
        Renderer.Present();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
        _copy?.Dispose();
    }

    // And black becomes red
    private static void MakeBlackAndWhite(Surface surface)
    {
        for (var y = 0; y < surface.Height; y++)
        {
            // A row can have unused bytes at its end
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
