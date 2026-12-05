// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/GenerateMipmaps.c of SDL_gpu_examples: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Shows the smallest mip map level of a texture: the GPU made it from the image, and it has a quarter of its width and height.
/// </summary>
internal sealed class GenerateMipmaps(Game game) : GpuExample(game)
{
    private const int MipmapLevelsCount = 3;

    private GpuTexture? _texture;

    public override bool TryStart()
    {
        // Uploads.cs has how the GPU makes them
        return Game.TryLoadTexture("Images/cube0.bmp", out _texture, MipmapLevelsCount);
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

        // Each level has half the width and height of the one before
        const int smallestLevel = MipmapLevelsCount - 1;
        commandBuffer.BlitTexture(new GpuBlitInfo
        {
            Source = new GpuBlitInfoTextureRegion
            {
                Texture = _texture!,
                MipMapLevel = smallestLevel,
                Bounds = new Rectangle { Width = _texture!.Width >> smallestLevel, Height = _texture.Height >> smallestLevel }
            },
            Destination = new GpuBlitInfoTextureRegion
            {
                Texture = swapchainTexture,
                Bounds = new Rectangle { Width = swapchainTexture.Width, Height = swapchainTexture.Height }
            },
            LoadOperation = GpuRenderTargetLoadOperation.DontCare,
            FilterMode = GpuSamplerFilterMode.Nearest
        });
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _texture?.Dispose();
    }
}
