// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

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
        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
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
