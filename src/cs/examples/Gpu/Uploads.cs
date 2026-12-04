// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using bottlenoselabs.SDL;

namespace Gpu;

/// <summary>
///     Gives data to the GPU. The CPU can't write to the GPU's buffers and textures: it writes to a transfer buffer, and the GPU copies
///     from it in a copy pass.
/// </summary>
internal static class Uploads
{
    /// <summary>
    ///     Creates a buffer with items in it, such as vertices or indices.
    /// </summary>
    public static bool TryCreateBuffer<T>(
        this GpuDevice device,
        ReadOnlySpan<T> items,
        GpuDataBufferUsages usages,
        [NotNullWhen(true)] out GpuDataBuffer? buffer)
        where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(items);
        if (!device.TryCreateDataBuffer<T>(items.Length, out buffer, usages: usages) ||
            !device.TryCreateUploadTransferBuffer(bytes.Length, out var transferBuffer))
        {
            return false;
        }

        bytes.CopyTo(transferBuffer.MapAsSpan());
        transferBuffer.Unmap();

        var commandBuffer = device.GetCommandBuffer();
        var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToDataBuffer(transferBuffer, 0, buffer, 0, bytes.Length);
        copyPass.End();
        commandBuffer.Submit();

        // SDL keeps it until the GPU has copied it
        transferBuffer.Dispose();
        return true;
    }

    /// <summary>
    ///     Creates a texture from an image in the game's assets, for shaders to sample.
    /// </summary>
    public static bool TryLoadTexture(
        this Game game,
        string path,
        [NotNullWhen(true)] out GpuTexture? texture)
    {
        texture = null;

        // The same as R8G8B8A8 on the GPU: SDL names these by the bytes of a whole number, whose first byte is the last one in the name
        if (!game.FileSystem.TryLoadImage(game.Assets.GetFullPath(path), out var image, PixelFormat.Abgr8888))
        {
            return false;
        }

        using (image)
        {
            using var textureOptions = new GpuTextureOptions
            {
                Type = GpuTextureType.TwoDimensional,
                Format = GpuTextureFormat.R8G8B8A8_UNORM,
                Usage = GpuTextureUsages.Sampler,
                Width = image.Width,
                Height = image.Height,
                LayersCountOrDepth = 1,
                MipmapLevelsCount = 1
            };
            var pixels = new byte[image.Width * image.Height * 4];
            Marshal.Copy(image.DataPointer, pixels, 0, pixels.Length);
            if (!game.Device.TryCreateTexture(textureOptions, out texture) ||
                !game.Device.TryCreateUploadTransferBuffer(pixels.Length, out var transferBuffer))
            {
                return false;
            }

            pixels.CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();

            var commandBuffer = game.Device.GetCommandBuffer();
            var copyPass = commandBuffer.BeginCopyPass();
            copyPass.UploadToTexture(transferBuffer, 0, texture, image.Width, image.Height);
            copyPass.End();
            commandBuffer.Submit();

            transferBuffer.Dispose();
            return true;
        }
    }
}
