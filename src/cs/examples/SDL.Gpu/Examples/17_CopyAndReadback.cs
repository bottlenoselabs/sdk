// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class CopyAndReadback(Game game) : GpuExample(game)
{
    private GpuTexture? _originalTexture;
    private GpuTexture? _textureCopy;
    private GpuTexture? _smallTexture;
    private GpuDataBuffer? _originalBuffer;
    private GpuDataBuffer? _bufferCopy;
    private bool _isTextureSame;
    private bool _isBufferSame;

    public override string Status =>
        $"the texture's copy is {(_isTextureSame ? "the same" : "different")}, the buffer's copy is {(_isBufferSame ? "the same" : "different")}";

    public override bool TryStart()
    {
        if (!Game.FileSystem.LoadImage(Game.Assets.GetFullPath("Images/ravioli.bmp"), PixelFormat.Abgr8888).TryGetValue(out var image))
        {
            return false;
        }

        using (image)
        {
            var pixels = new byte[image.Width * image.Height * 4];
            Marshal.Copy(image.DataPointer, pixels, 0, pixels.Length);
            ReadOnlySpan<uint> numbers = [2, 4, 8, 16, 32, 64, 128, 0];
            return CreateTexture(image.Width, image.Height, GpuTextureUsages.Sampler).TryGetValue(out _originalTexture) &&
                   CreateTexture(image.Width, image.Height, GpuTextureUsages.Sampler).TryGetValue(out _textureCopy) &&
                   CreateTexture(
                       image.Width / 2,
                       image.Height / 2,
                       GpuTextureUsages.Sampler | GpuTextureUsages.ColorRenderTarget).TryGetValue(out _smallTexture) &&
                   Device.CreateDataBuffer<uint>(numbers.Length, usages: GpuDataBufferUsages.GraphicsStorageRead).TryGetValue(out _originalBuffer) &&
                   Device.CreateDataBuffer<uint>(numbers.Length, usages: GpuDataBufferUsages.GraphicsStorageRead).TryGetValue(out _bufferCopy) &&
                   TryCopyAndCompare(pixels, MemoryMarshal.AsBytes(numbers));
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
        Blit(
            commandBuffer,
            _originalTexture!,
            swapchainTexture,
            new Rectangle { Width = halfWidth, Height = halfHeight },
            GpuRenderTargetLoadOperation.Clear);
        Blit(
            commandBuffer,
            _textureCopy!,
            swapchainTexture,
            new Rectangle { X = halfWidth, Width = halfWidth, Height = halfHeight },
            GpuRenderTargetLoadOperation.Load);
        Blit(
            commandBuffer,
            _smallTexture!,
            swapchainTexture,
            new Rectangle { X = halfWidth / 2, Y = halfHeight, Width = halfWidth, Height = halfHeight },
            GpuRenderTargetLoadOperation.Load);
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _originalTexture?.Dispose();
        _textureCopy?.Dispose();
        _smallTexture?.Dispose();
        _originalBuffer?.Dispose();
        _bufferCopy?.Dispose();
    }

    private static void Blit(
        GpuCommandBuffer commandBuffer,
        GpuTexture source,
        GpuTexture destination,
        Rectangle destinationBounds,
        GpuRenderTargetLoadOperation loadOperation,
        GpuSamplerFilterMode filterMode = GpuSamplerFilterMode.Nearest)
    {
        commandBuffer.BlitTexture(new GpuBlitInfo
        {
            Source = new GpuBlitInfoTextureRegion
            {
                Texture = source,
                Bounds = new Rectangle { Width = source.Width, Height = source.Height }
            },
            Destination = new GpuBlitInfoTextureRegion { Texture = destination, Bounds = destinationBounds },
            LoadOperation = loadOperation,
            ClearColor = Rgba32F.Black,
            FilterMode = filterMode
        });
    }

    private Result<GpuTexture> CreateTexture(
        int width,
        int height,
        GpuTextureUsages usages)
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = usages,
            Width = width,
            Height = height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return Device.CreateTexture(textureOptions);
    }

    private bool TryCopyAndCompare(ReadOnlySpan<byte> pixels, ReadOnlySpan<byte> numbers)
    {
        var size = pixels.Length + numbers.Length;
        if (!Device.CreateUploadTransferBuffer(size).TryGetValue(out var uploadBuffer))
        {
            return false;
        }

        using (uploadBuffer)
        {
            if (!Device.CreateDownloadTransferBuffer(size).TryGetValue(out var downloadBuffer))
            {
                return false;
            }

            using (downloadBuffer)
            {
                var uploadedBytes = uploadBuffer.MapAsSpan();
                pixels.CopyTo(uploadedBytes);
                numbers.CopyTo(uploadedBytes[pixels.Length..]);
                uploadBuffer.Unmap();

                if (!TryCopy(uploadBuffer, downloadBuffer, pixels.Length, numbers.Length))
                {
                    return false;
                }

                var downloadedBytes = downloadBuffer.MapAsSpan();
                _isTextureSame = downloadedBytes[..pixels.Length].SequenceEqual(pixels);
                _isBufferSame = downloadedBytes[pixels.Length..].SequenceEqual(numbers);
                downloadBuffer.Unmap();
                return true;
            }
        }
    }

    private bool TryCopy(
        GpuTransferBuffer uploadBuffer,
        GpuTransferBuffer downloadBuffer,
        int pixelsSize,
        int numbersSize)
    {
        if (_originalBuffer == null || _bufferCopy == null)
        {
            return false;
        }

        var (width, height) = (_originalTexture!.Width, _originalTexture.Height);
        var original = new GpuTextureLocation { Texture = _originalTexture };
        var copy = new GpuTextureLocation { Texture = _textureCopy! };
        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return false;
        }

        var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToTexture(uploadBuffer, 0, _originalTexture, width, height);
        copyPass.CopyTexture(original, copy, width, height);
        copyPass.UploadToDataBuffer(uploadBuffer, pixelsSize, _originalBuffer, 0, numbersSize);
        copyPass.CopyDataBuffer(_originalBuffer, 0, _bufferCopy, 0, numbersSize);
        copyPass.End();

        Blit(
            commandBuffer,
            _originalTexture,
            _smallTexture!,
            new Rectangle { Width = _smallTexture!.Width, Height = _smallTexture.Height },
            GpuRenderTargetLoadOperation.DontCare,
            GpuSamplerFilterMode.Linear);

        copyPass = commandBuffer.BeginCopyPass();
        copyPass.DownloadFromTexture(copy, width, height, downloadBuffer);
        copyPass.DownloadFromDataBuffer(_bufferCopy, 0, downloadBuffer, pixelsSize, numbersSize);
        copyPass.End();

        if (!commandBuffer.SubmitWithFence().TryGetValue(out var fence))
        {
            return false;
        }

        using (fence)
        {
            return !fence.Wait().IsError;
        }
    }
}
