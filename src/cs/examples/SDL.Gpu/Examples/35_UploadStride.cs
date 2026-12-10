// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class UploadStride(Game game) : GpuExample(game)
{
    private const int SliceCount = 4;

    private const int UnusedPixelsPerRow = 18;
    private const int UnusedRowsPerSlice = 28;

    private GpuTexture? _texture;

    public override bool TryStart()
    {
        if (!Game.FileSystem.LoadImage(Game.Assets.GetFullPath("Images/cube0.bmp"), PixelFormat.Abgr8888).TryGetValue(out var image))
        {
            return false;
        }

        using (image)
        {
            return TryCreateTexture(image);
        }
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
        for (var slice = 0; slice < SliceCount; slice++)
        {
            var (column, row) = (slice % 2, slice / 2);
            commandBuffer.BlitTexture(new GpuBlitInfo
            {
                Source = new GpuBlitInfoTextureRegion
                {
                    Texture = _texture!,
                    LayerOrDepthPlane = slice,
                    Bounds = new Rectangle { Width = _texture!.Width, Height = _texture.Height }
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

    private bool TryCreateTexture(Surface image)
    {
        var pixelsPerRow = image.Width + UnusedPixelsPerRow;
        var rowsPerSlice = image.Height + UnusedRowsPerSlice;

        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.ThreeDimensional,
            Format = GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = GpuTextureUsages.Sampler,
            Width = image.Width,
            Height = image.Height,
            LayersCountOrDepth = SliceCount,
            MipmapLevelsCount = 1
        };
        if (!Device.CreateTexture(textureOptions).TryGetValue(out _texture) ||
            !Device.CreateUploadTransferBuffer(pixelsPerRow * rowsPerSlice * SliceCount * 4).TryGetValue(out var transferBuffer))
        {
            return false;
        }

        var imagePixels = new int[image.Width * image.Height];
        Marshal.Copy(image.DataPointer, imagePixels, 0, imagePixels.Length);
        var pixels = MemoryMarshal.Cast<byte, int>(transferBuffer.MapAsSpan());
        pixels.Clear();
        for (var slice = 0; slice < SliceCount; slice++)
        {
            for (var row = 0; row < image.Height; row++)
            {
                var start = ((slice * rowsPerSlice) + row) * pixelsPerRow;
                imagePixels.AsSpan(row * image.Width, image.Width).CopyTo(pixels[start..]);
            }
        }

        transferBuffer.Unmap();

        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return false;
        }

        var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToTexture(
            transferBuffer,
            0,
            _texture,
            image.Width,
            image.Height,
            SliceCount,
            pixelsPerRow: pixelsPerRow,
            rowsPerLayer: rowsPerSlice);
        copyPass.End();
        commandBuffer.Submit();
        transferBuffer.Dispose();
        return true;
    }
}
