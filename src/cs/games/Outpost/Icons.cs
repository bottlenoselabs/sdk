// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Outpost;

/// <summary>
///     The icons in Assets/Raw/Icons: white, so the user interface draws them in any color.
/// </summary>
internal enum Icon
{
    Battery,
    Bolt,
    Bullet,
    Card,
    Chip,
    Cross,
    Crosshair,
    Heart,
    Lock,
    Shield
}

/// <summary>
///     The icons' textures.
/// </summary>
internal sealed class Icons : IDisposable
{
    private readonly GpuTexture[] _textures;

    private Icons(GpuTexture[] textures)
    {
        _textures = textures;
    }

    public GpuTexture this[Icon icon] => _textures[(int)icon];

    public static bool TryLoad(
        Application game,
        GpuDevice device,
        GpuTextureFormat windowFormat,
        [NotNullWhen(true)] out Icons? icons)
    {
        var names = Enum.GetNames<Icon>();
        var loading = new Icons(new GpuTexture[names.Length]);
        for (var i = 0; i < names.Length; i++)
        {
            if (!TryLoadTexture(game, device, $"Icons/{names[i]}.png", windowFormat, out loading._textures[i]))
            {
                loading.Dispose();
                icons = null;
                return false;
            }
        }

        icons = loading;
        return true;
    }

    public void Dispose()
    {
        // Those that were loaded, if one wasn't
        foreach (var texture in _textures)
        {
            texture?.Dispose();
        }
    }

    // The pixels are sRGB, so the texture is too if the window's is: then the GPU makes them linear to blend them
    private static bool TryLoadTexture(
        Application game,
        GpuDevice device,
        string path,
        GpuTextureFormat windowFormat,
        out GpuTexture texture)
    {
        texture = null!;
        if (!game.FileSystem.TryLoadImage(game.Assets.GetFullPath(path), out var image, PixelFormat.Abgr8888))
        {
            return false;
        }

        using (image)
        {
            var isSrgb = windowFormat is GpuTextureFormat.R8G8B8A8_UNORM_SRGB or GpuTextureFormat.B8G8R8A8_UNORM_SRGB;
            using var options = new GpuTextureOptions
            {
                Name = path,
                Type = GpuTextureType.TwoDimensional,
                Format = isSrgb ? GpuTextureFormat.R8G8B8A8_UNORM_SRGB : GpuTextureFormat.R8G8B8A8_UNORM,
                Usage = GpuTextureUsages.Sampler,
                Width = image.Width,
                Height = image.Height,
                LayersCountOrDepth = 1,
                MipmapLevelsCount = 1
            };
            var byteCount = image.Width * image.Height * 4;
            if (!device.TryCreateTexture(options, out var created))
            {
                return false;
            }

            texture = created;
            if (!device.TryCreateUploadTransferBuffer(byteCount, out var transferBuffer))
            {
                return false;
            }

            // SDL keeps the buffer until the GPU has copied it
            using (transferBuffer)
            {
                var pixels = new byte[byteCount];
                Marshal.Copy(image.DataPointer, pixels, 0, byteCount);
                pixels.CopyTo(transferBuffer.MapAsSpan());
                transferBuffer.Unmap();
                var commandBuffer = device.GetCommandBuffer();
                using (var copyPass = commandBuffer.BeginCopyPass())
                {
                    copyPass.UploadToTexture(transferBuffer, 0, texture, image.Width, image.Height);
                    copyPass.End();
                }

                commandBuffer.Submit();
                return true;
            }
        }
    }
}
