// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

public sealed partial class GpuDevice
{
    private const int LevelAlignment = 16;

    private readonly List<GpuTexture> _assetTextures = [];

    private readonly HashSet<TextureFileFormat> _decompressedFormats = [];

    internal bool IsDecompressingTextures { get; set; }

    public bool TryLoadTexture(string name, [NotNullWhen(true)] out GpuTexture? texture)
    {
        texture = TryReadTextureAsset(name, out var file) ? CreateTexture(name, file, null, null) : null;
        if (texture == null)
        {
            return false;
        }

        texture.AssetName = name;
        _assetTextures.Add(texture);
        return true;
    }

    public bool TryCreateTexture(
        string name,
        byte[] cookedTexture,
        [NotNullWhen(true)] out GpuTexture? texture,
        GpuCommandBuffer? commandBuffer = null,
        bool? isSrgb = null)
    {
        TextureFile file;
        try
        {
            file = TextureFile.Read(cookedTexture);
        }
        catch (InvalidDataException exception)
        {
            LogTextureLoadFailed(name, exception.Message);
            texture = null;
            return false;
        }

        texture = CreateTexture(name, file, commandBuffer, isSrgb);
        return texture != null;
    }

    internal void UntrackAsset(GpuTexture texture)
    {
        _assetTextures.Remove(texture);
    }

    private static TextureFileFormat GetFormat(TextureFileFormat format, bool? isSrgb)
    {
        return (format, isSrgb) switch
        {
            (TextureFileFormat.Rgba8 or TextureFileFormat.Rgba8Srgb, true) => TextureFileFormat.Rgba8Srgb,
            (TextureFileFormat.Rgba8 or TextureFileFormat.Rgba8Srgb, false) => TextureFileFormat.Rgba8,
            (TextureFileFormat.Bc7 or TextureFileFormat.Bc7Srgb, true) => TextureFileFormat.Bc7Srgb,
            (TextureFileFormat.Bc7 or TextureFileFormat.Bc7Srgb, false) => TextureFileFormat.Bc7,
            _ => format
        };
    }

    private static int Align(int offset)
    {
        return (offset + LevelAlignment - 1) / LevelAlignment * LevelAlignment;
    }

    private GpuTexture? CreateTexture(
        string name,
        TextureFile file,
        GpuCommandBuffer? commandBuffer,
        bool? isSrgb)
    {
        var fileFormat = GetFormat(file.Format, isSrgb);
        var isSupported = !TextureFile.IsCompressedFormat(fileFormat) ||
                          IsTextureFormatSupported((GpuTextureFormat)fileFormat, GpuTextureType.TwoDimensional, GpuTextureUsages.Sampler);
        var format = isSupported && !IsDecompressingTextures ? fileFormat : TextureDecoder.GetDecompressedFormat(fileFormat);
        if (!isSupported && _decompressedFormats.Add(fileFormat))
        {
            LogTextureDecompressed((GpuTextureFormat)fileFormat, (GpuTextureFormat)format);
        }

        using var options = new GpuTextureOptions
        {
            Name = name,
            Type = GpuTextureType.TwoDimensional,
            Format = (GpuTextureFormat)format,
            Usage = GpuTextureUsages.Sampler,
            Width = file.Width,
            Height = file.Height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = file.LevelCount
        };
        GpuTexture? texture = null;
        try
        {
            if (!TryCreateTexture(options, out texture))
            {
                LogTextureLoadFailed(name, "the GPU couldn't create it");
                return null;
            }

            if (!TryUpload(file, fileFormat, texture, commandBuffer))
            {
                LogTextureLoadFailed(name, "it couldn't be copied to the GPU");
                return null;
            }

            var created = texture;
            texture = null;
            return created;
        }
        finally
        {
            ((IDisposable?)texture)?.Dispose();
        }
    }

    private bool TryUpload(
        TextureFile file,
        TextureFileFormat fileFormat,
        GpuTexture texture,
        GpuCommandBuffer? commandBuffer)
    {
        var format = (TextureFileFormat)texture.Format;
        var length = 0;
        for (var level = 0; level < file.LevelCount; level++)
        {
            var (width, height) = file.GetLevelSize(level);
            length = Align(length) + TextureFile.GetLevelLength(format, width, height);
        }

        GpuTransferBuffer? transferBuffer = null;
        try
        {
            if (!TryCreateUploadTransferBuffer(length, out transferBuffer))
            {
                return false;
            }

            var destination = transferBuffer.MapAsSpan();
            if (destination.IsEmpty)
            {
                return false;
            }

            var offset = 0;
            for (var level = 0; level < file.LevelCount; level++)
            {
                var (width, height) = file.GetLevelSize(level);
                offset = Align(offset);
                var levelDestination = destination[offset..];
                if (format == fileFormat)
                {
                    file.GetLevel(level).Span.CopyTo(levelDestination);
                }
                else
                {
                    TextureDecoder.Decompress(fileFormat, width, height, file.GetLevel(level).Span, levelDestination);
                }

                offset += TextureFile.GetLevelLength(format, width, height);
            }

            transferBuffer.Unmap();
            var buffer = commandBuffer ?? GetCommandBuffer();
            using (var copyPass = buffer.BeginCopyPass())
            {
                offset = 0;
                for (var level = 0; level < file.LevelCount; level++)
                {
                    var (width, height) = file.GetLevelSize(level);
                    offset = Align(offset);
                    copyPass.UploadToTexture(transferBuffer, offset, new GpuTextureLocation { Texture = texture, MipMapLevel = level }, width, height);
                    offset += TextureFile.GetLevelLength(format, width, height);
                }

                copyPass.End();
            }

            if (commandBuffer == null)
            {
                buffer.Submit();
            }

            return true;
        }
        finally
        {
            transferBuffer?.Dispose();
        }
    }

    private void ReloadTextures(string name)
    {
        var textures = _assetTextures.Where(texture => texture.AssetName == name).ToList();
        if (textures.Count == 0)
        {
            return;
        }

        if (!TryReadTextureAsset(name, out var file))
        {
            LogTextureReloadFailed(name);
            return;
        }

        foreach (var texture in textures)
        {
            using var reloaded = CreateTexture(name, file, null, null);
            if (reloaded == null)
            {
                LogTextureReloadFailed(name);
                return;
            }

            texture.Exchange(reloaded);
        }

        LogTextureReloaded(name);
    }

    private bool TryReadTextureAsset(string name, [NotNullWhen(true)] out TextureFile? file)
    {
        file = null;
        try
        {
            file = TextureFile.Read(File.ReadAllBytes(Application.Current.Assets.GetFullPath(name + TextureFile.Extension)));
            return true;
        }
        catch (InvalidDataException exception)
        {
            LogTextureLoadFailed(name, exception.Message);
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogTextureLoadFailed(name, $"{exception.Message} Cook the assets with Assetyard: assetyard cook");
            return false;
        }
    }

    [LoggerMessage(LogEventId.TextureLoadFailed, LogLevel.Error, "Loading the texture {Name} failed: {Reason}")]
    private partial void LogTextureLoadFailed(string name, string reason);

    [LoggerMessage(LogEventId.TextureReloaded, LogLevel.Information, "Hot reload: reloaded the texture {Name}")]
    private partial void LogTextureReloaded(string name);

    [LoggerMessage(LogEventId.TextureReloadFailed, LogLevel.Error, "Hot reload: reloading the texture {Name} failed; the previous one stays in use")]
    private partial void LogTextureReloadFailed(string name);

    [LoggerMessage(
        LogEventId.TextureDecompressed,
        LogLevel.Information,
        "The GPU can't read {Format} textures, so they're decompressed to {DecompressedFormat}, which takes more of its memory")]
    private partial void LogTextureDecompressed(GpuTextureFormat format, GpuTextureFormat decompressedFormat);
}
