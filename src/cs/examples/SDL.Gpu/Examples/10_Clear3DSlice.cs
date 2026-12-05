// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/Clear3DSlice.c of SDL_gpu_examples: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Fills each slice of a 3D texture with a color, and copies them to the four quarters of the window.
/// </summary>
internal sealed class Clear3DSlice(Game game) : GpuExample(game)
{
    private const int TextureSize = 64;

    private static readonly Rgba32F[] SliceColors = [Rgba32F.Red, Rgba32F.Lime, Rgba32F.Blue, Rgba32F.Magenta];

    private GpuTexture? _texture;

    public override bool TryStart()
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.ThreeDimensional,
            Format = Window.Swapchain!.TextureFormat,
            Usage = GpuTextureUsages.ColorRenderTarget | GpuTextureUsages.Sampler,
            Width = TextureSize,
            Height = TextureSize,
            LayersCountOrDepth = SliceColors.Length,
            MipmapLevelsCount = 1
        };
        return Device.TryCreateTexture(textureOptions, out _texture);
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

        for (var slice = 0; slice < SliceColors.Length; slice++)
        {
            // Cycling gives another texture if the GPU still uses this one for the last frame. Only for the first slice: the others are
            // in the same texture
            var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
            {
                Texture = _texture,
                LayerOrDepthPlane = slice,
                ClearColor = SliceColors[slice],
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.Store,
                IsTextureCycled = slice == 0
            });
            renderPass.End();
        }

        var (halfWidth, halfHeight) = (swapchainTexture.Width / 2, swapchainTexture.Height / 2);
        for (var slice = 0; slice < SliceColors.Length; slice++)
        {
            var (column, row) = (slice % 2, slice / 2);
            commandBuffer.BlitTexture(new GpuBlitInfo
            {
                Source = new GpuBlitInfoTextureRegion
                {
                    Texture = _texture!,
                    LayerOrDepthPlane = slice,
                    Bounds = new Rectangle { Width = TextureSize, Height = TextureSize }
                },
                Destination = new GpuBlitInfoTextureRegion
                {
                    Texture = swapchainTexture,
                    Bounds = new Rectangle { X = column * halfWidth, Y = row * halfHeight, Width = halfWidth, Height = halfHeight }
                },
                LoadOperation = slice == 0 ? GpuRenderTargetLoadOperation.DontCare : GpuRenderTargetLoadOperation.Load,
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
