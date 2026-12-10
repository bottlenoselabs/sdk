// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class GenerateMipmaps(Game game) : GpuExample(game)
{
    private const int MipmapLevelsCount = 3;

    private GpuTexture? _texture;

    public override bool TryStart()
    {
        return Game.TryLoadTexture("Images/cube0.bmp", out _texture, MipmapLevelsCount);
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
