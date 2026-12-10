// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu;

internal static class Uploads
{
    public static bool TryCreateBuffer<T>(
        this GpuDevice device,
        ReadOnlySpan<T> items,
        GpuDataBufferUsages usages,
        [NotNullWhen(true)] out GpuDataBuffer? buffer)
        where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(items);
        if (!device.CreateDataBuffer<T>(items.Length, usages: usages).TryGetValue(out buffer) ||
            !device.CreateUploadTransferBuffer(bytes.Length).TryGetValue(out var transferBuffer))
        {
            return false;
        }

        bytes.CopyTo(transferBuffer.MapAsSpan());
        transferBuffer.Unmap();

        if (!device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return false;
        }

        var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToDataBuffer(transferBuffer, 0, buffer, 0, bytes.Length);
        copyPass.End();
        commandBuffer.Submit();

        transferBuffer.Dispose();
        return true;
    }

    public static bool TryLoadPixels(
        this Game game,
        string path,
        [NotNullWhen(true)] out byte[]? pixels)
    {
        pixels = null;
        if (!game.FileSystem.LoadImage(game.Assets.GetFullPath(path), PixelFormat.Abgr8888).TryGetValue(out var image))
        {
            return false;
        }

        using (image)
        {
            pixels = new byte[image.Width * image.Height * 4];
            Marshal.Copy(image.DataPointer, pixels, 0, pixels.Length);
            return true;
        }
    }

    public static bool TryLoadTexture(
        this Game game,
        string path,
        [NotNullWhen(true)] out GpuTexture? texture,
        int mipmapLevelsCount = 1,
        GpuTextureUsages usages = GpuTextureUsages.Sampler)
    {
        texture = null;

        if (!game.FileSystem.LoadImage(game.Assets.GetFullPath(path), PixelFormat.Abgr8888).TryGetValue(out var image))
        {
            return false;
        }

        using (image)
        {
            using var textureOptions = new GpuTextureOptions
            {
                Type = GpuTextureType.TwoDimensional,
                Format = GpuTextureFormat.R8G8B8A8_UNORM,
                Usage = mipmapLevelsCount == 1 ? usages : usages | GpuTextureUsages.ColorRenderTarget,
                Width = image.Width,
                Height = image.Height,
                LayersCountOrDepth = 1,
                MipmapLevelsCount = mipmapLevelsCount
            };
            var pixels = new byte[image.Width * image.Height * 4];
            Marshal.Copy(image.DataPointer, pixels, 0, pixels.Length);
            if (!game.Device.CreateTexture(textureOptions).TryGetValue(out texture) ||
                !game.Device.CreateUploadTransferBuffer(pixels.Length).TryGetValue(out var transferBuffer))
            {
                return false;
            }

            pixels.CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();

            if (!game.Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
            {
                return false;
            }

            var copyPass = commandBuffer.BeginCopyPass();
            copyPass.UploadToTexture(transferBuffer, 0, texture, image.Width, image.Height);
            copyPass.End();
            if (mipmapLevelsCount > 1)
            {
                commandBuffer.GenerateMipmaps(texture);
            }

            commandBuffer.Submit();

            transferBuffer.Dispose();
            return true;
        }
    }

    public static bool TryLoadTexture(
        this Game game,
        GpuTextureType type,
        ReadOnlySpan<string> paths,
        [NotNullWhen(true)] out GpuTexture? texture)
    {
        texture = null;
        for (var layer = 0; layer < paths.Length; layer++)
        {
            if (!game.FileSystem.LoadImage(game.Assets.GetFullPath(paths[layer]), PixelFormat.Abgr8888).TryGetValue(out var image))
            {
                return false;
            }

            using (image)
            {
                if (texture == null)
                {
                    using var textureOptions = new GpuTextureOptions
                    {
                        Type = type,
                        Format = GpuTextureFormat.R8G8B8A8_UNORM,
                        Usage = GpuTextureUsages.Sampler,
                        Width = image.Width,
                        Height = image.Height,
                        LayersCountOrDepth = paths.Length,
                        MipmapLevelsCount = 1
                    };
                    if (!game.Device.CreateTexture(textureOptions).TryGetValue(out texture))
                    {
                        return false;
                    }
                }

                var pixels = new byte[image.Width * image.Height * 4];
                Marshal.Copy(image.DataPointer, pixels, 0, pixels.Length);
                if (!game.Device.CreateUploadTransferBuffer(pixels.Length).TryGetValue(out var transferBuffer))
                {
                    return false;
                }

                pixels.CopyTo(transferBuffer.MapAsSpan());
                transferBuffer.Unmap();

                if (!game.Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
                {
                    return false;
                }

                var copyPass = commandBuffer.BeginCopyPass();
                copyPass.UploadToTexture(
                    transferBuffer,
                    0,
                    new GpuTextureLocation { Texture = texture, Layer = layer },
                    image.Width,
                    image.Height);
                copyPass.End();
                commandBuffer.Submit();
                transferBuffer.Dispose();
            }
        }

        return texture != null;
    }

    public static bool TryLoadHdrTexture(
        this Game game,
        string path,
        [NotNullWhen(true)] out GpuTexture? texture,
        GpuTextureUsages usages = GpuTextureUsages.Sampler)
    {
        var image = HdrImage.Read(File.ReadAllBytes(game.Assets.GetFullPath(path)));
        var bytes = MemoryMarshal.AsBytes<Half>(image.Values);
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = GpuTextureFormat.R16G16B16A16_FLOAT,
            Usage = usages,
            Width = image.Width,
            Height = image.Height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        if (!game.Device.CreateTexture(textureOptions).TryGetValue(out texture) ||
            !game.Device.CreateUploadTransferBuffer(bytes.Length).TryGetValue(out var transferBuffer))
        {
            return false;
        }

        bytes.CopyTo(transferBuffer.MapAsSpan());
        transferBuffer.Unmap();

        if (!game.Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return false;
        }

        var copyPass = commandBuffer.BeginCopyPass();
        copyPass.UploadToTexture(transferBuffer, 0, texture, image.Width, image.Height);
        copyPass.End();
        commandBuffer.Submit();
        transferBuffer.Dispose();
        return true;
    }
}
