// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/CopyAndReadback.c of SDL_gpu_examples: see README.md
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Copies a texture and a buffer on the GPU, and gets the copies back to the CPU, to compare them with the originals. The window has the
///     texture, its copy, and one of half the size.
/// </summary>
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
        // The same as R8G8B8A8 on the GPU
        if (!Game.FileSystem.TryLoadImage(Game.Assets.GetFullPath("Images/ravioli.bmp"), out var image, PixelFormat.Abgr8888))
        {
            return false;
        }

        using (image)
        {
            var pixels = new byte[image.Width * image.Height * 4];
            Marshal.Copy(image.DataPointer, pixels, 0, pixels.Length);
            ReadOnlySpan<uint> numbers = [2, 4, 8, 16, 32, 64, 128, 0];
            return TryCreateTexture(image.Width, image.Height, GpuTextureUsages.Sampler, out _originalTexture) &&
                   TryCreateTexture(image.Width, image.Height, GpuTextureUsages.Sampler, out _textureCopy) &&
                   TryCreateTexture(
                       image.Width / 2,
                       image.Height / 2,
                       GpuTextureUsages.Sampler | GpuTextureUsages.ColorRenderTarget,
                       out _smallTexture) &&
                   Device.TryCreateDataBuffer<uint>(numbers.Length, out _originalBuffer, usages: GpuDataBufferUsages.GraphicsStorageRead) &&
                   Device.TryCreateDataBuffer<uint>(numbers.Length, out _bufferCopy, usages: GpuDataBufferUsages.GraphicsStorageRead) &&
                   TryCopyAndCompare(pixels, MemoryMarshal.AsBytes(numbers));
        }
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

        // The original at the top left, its copy at the top right, and the small one below them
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

    private bool TryCreateTexture(
        int width,
        int height,
        GpuTextureUsages usages,
        [NotNullWhen(true)] out GpuTexture? texture)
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
        return Device.TryCreateTexture(textureOptions, out texture);
    }

    private bool TryCopyAndCompare(ReadOnlySpan<byte> pixels, ReadOnlySpan<byte> numbers)
    {
        // Both transfer buffers have the texture's pixels first, and then the buffer's numbers
        var size = pixels.Length + numbers.Length;
        if (!Device.TryCreateUploadTransferBuffer(size, out var uploadBuffer))
        {
            return false;
        }

        using (uploadBuffer)
        {
            if (!Device.TryCreateDownloadTransferBuffer(size, out var downloadBuffer))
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
        var (width, height) = (_originalTexture!.Width, _originalTexture.Height);
        var original = new GpuTextureLocation { Texture = _originalTexture };
        var copy = new GpuTextureLocation { Texture = _textureCopy! };
        var commandBuffer = Device.GetCommandBuffer();

        // From the CPU to the originals, and from those to the copies
        var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToTexture(uploadBuffer, 0, _originalTexture, width, height);
        copyPass.CopyTexture(original, copy, width, height);
        copyPass.UploadToDataBuffer(uploadBuffer, pixelsSize, _originalBuffer, 0, numbersSize);
        copyPass.CopyDataBuffer(_originalBuffer, 0, _bufferCopy, 0, numbersSize);
        copyPass.End();

        // Copying in a copy pass can't change the size, but this can
        Blit(
            commandBuffer,
            _originalTexture,
            _smallTexture!,
            new Rectangle { Width = _smallTexture!.Width, Height = _smallTexture.Height },
            GpuRenderTargetLoadOperation.DontCare,
            GpuSamplerFilterMode.Linear);

        // From the copies back to the CPU
        copyPass = commandBuffer.BeginCopyPass();
        copyPass.DownloadFromTexture(copy, width, height, downloadBuffer);
        copyPass.DownloadFromDataBuffer(_bufferCopy, 0, downloadBuffer, pixelsSize, numbersSize);
        copyPass.End();

        // The GPU does all of this later: the fence tells when it's done
        if (!commandBuffer.TrySubmitWithFence(out var fence))
        {
            return false;
        }

        using (fence)
        {
            return fence.TryWait();
        }
    }
}
