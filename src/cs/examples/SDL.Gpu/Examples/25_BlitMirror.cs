// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/BlitMirror.c of SDL_gpu_examples: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Copies an image to the four quarters of the window, with each way to mirror it.
/// </summary>
internal sealed class BlitMirror(Game game) : GpuExample(game)
{
    private static readonly FlipMode[] FlipModes = [FlipMode.None, FlipMode.Horizontal, FlipMode.Vertical, FlipMode.HorizontalAndVertical];

    private GpuTexture? _texture;

    public override bool TryStart()
    {
        return Game.TryLoadTexture("Images/ravioli.bmp", out _texture);
    }

    public override void OnDraw()
    {
        var commandBuffer = Device.GetCommandBuffer();
        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            // The window is minimized, for example: nothing to draw into this frame
            commandBuffer.Submit();
            return;
        }

        var (halfWidth, halfHeight) = (swapchainTexture.Width / 2, swapchainTexture.Height / 2);
        for (var i = 0; i < FlipModes.Length; i++)
        {
            var (column, row) = (i % 2, i / 2);
            commandBuffer.BlitTexture(new GpuBlitInfo
            {
                Source = new GpuBlitInfoTextureRegion
                {
                    Texture = _texture!,
                    Bounds = new Rectangle { Width = _texture!.Width, Height = _texture.Height }
                },
                Destination = new GpuBlitInfoTextureRegion
                {
                    Texture = swapchainTexture,
                    Bounds = new Rectangle { X = column * halfWidth, Y = row * halfHeight, Width = halfWidth, Height = halfHeight }
                },

                // The first one clears the whole window, and not only its quarter
                LoadOperation = i == 0 ? GpuRenderTargetLoadOperation.Clear : GpuRenderTargetLoadOperation.Load,
                ClearColor = Rgba32F.Black,
                FlipMode = FlipModes[i],
                FilterMode = GpuSamplerFilterMode.Nearest
            });
        }

        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }
}
