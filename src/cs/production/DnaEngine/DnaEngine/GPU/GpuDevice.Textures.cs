// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Textures loaded from cooked assets, and hot reload.
/// </summary>
public sealed partial class GpuDevice
{
    // Vulkan needs each level to start at a multiple of its block's or pixel's length, and of 4
    private const int LevelAlignment = 16;

    private readonly List<GpuTexture> _assetTextures = [];

    // The compressed formats that this GPU can't read, and that were decompressed: said once each
    private readonly HashSet<TextureFileFormat> _decompressedFormats = [];

    /// <summary>
    ///     Gets or sets a value indicating whether compressed textures are decompressed on the CPU even when the GPU can read them: for
    ///     testing what GPUs without them get.
    /// </summary>
    internal bool IsDecompressingTextures { get; set; }

    /// <summary>
    ///     Attempts to load a texture from the cooked assets, as Assetyard cooks it: a <c>.texture</c> file, usually compressed, with its
    ///     mipmaps. A GPU that can't read the compressed format, such as many phones', gets it decompressed, which takes more of its memory.
    ///     With hot reload, the texture is reloaded when its asset is cooked again.
    /// </summary>
    /// <param name="name">
    ///     The texture's path relative to <see cref="Assets.Directory" />, without its extension: <c>Textures/Stone</c>.
    /// </param>
    /// <param name="texture">If successful, the texture, for shaders to sample; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the texture was loaded; otherwise, <c>false</c>, and the reason is logged.</returns>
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

    /// <summary>
    ///     Attempts to create a texture from the contents of a <c>.texture</c> file that Assetyard cooked. For libraries that have textures
    ///     in other files, such as models; games use <see cref="TryLoadTexture(string, out GpuTexture?)" />.
    /// </summary>
    /// <param name="name">What to call the texture, when it fails and in tools that capture the GPU's frames.</param>
    /// <param name="cookedTexture">The file's contents.</param>
    /// <param name="texture">If successful, the texture, for shaders to sample; otherwise, <c>null</c>.</param>
    /// <param name="commandBuffer">
    ///     The command buffer that copies the texture to the GPU, which the caller submits; or <c>null</c>, for one that's submitted now.
    /// </param>
    /// <param name="isSrgb">
    ///     Whether the GPU reads the texture's colors as sRGB, and makes them linear for shaders: <c>true</c> for colors that are seen,
    ///     and <c>false</c> for data such as roughness. Or <c>null</c>, for what Assetyard cooked it for. Only for textures with red, green,
    ///     blue and alpha.
    /// </param>
    /// <returns><c>true</c> if the texture was created; otherwise, <c>false</c>, and the reason is logged.</returns>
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

    // The format with its colors in sRGB or not; formats without colors don't have that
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

    // The texture; or null, after logging why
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

            // The caller's now
            var created = texture;
            texture = null;
            return created;
        }
        finally
        {
            // IDisposable's: GpuTexture's own Dispose, which ignores swapchain textures, hides it, and CA2000 doesn't count that one
            ((IDisposable?)texture)?.Dispose();
        }
    }

    // Every level from one transfer buffer, decompressed first when the texture's format isn't the file's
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
            // SDL keeps the buffer until the GPU has copied it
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
            // Disposed with the previous texture, after the exchange
            using var reloaded = CreateTexture(name, file, null, null);
            if (reloaded == null)
            {
                // The previous one stays in use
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
