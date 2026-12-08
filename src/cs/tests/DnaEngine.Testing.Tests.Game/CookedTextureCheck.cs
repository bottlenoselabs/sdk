// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     Checks what the GPU reads of cooked textures: of each format, with mipmaps that end in parts of blocks, as the GPU reads them and
///     decompressed on the CPU. Each level is drawn into an uncompressed texture, which is downloaded and compared with what the CPU
///     decompresses.
/// </summary>
internal static class CookedTextureCheck
{
    // Whole blocks, and levels of 10 by 6, 5 by 3, 2 by 1 and 1 by 1 pixels
    private const int Width = 20;
    private const int Height = 12;

    /// <summary>
    ///     Gets what's wrong: nothing, or a line for each pixel, up to 20.
    /// </summary>
    public static string Run(GpuDevice device)
    {
        var wrong = new List<string>();
        var random = new RandomNumbers(1);
        foreach (var format in new[] { TextureFileFormat.Bc7, TextureFileFormat.Bc5, TextureFileFormat.Bc4, TextureFileFormat.Rgba8 })
        {
            var file = CreateFile(format, random);
            foreach (var isDecompressing in new[] { false, true })
            {
                device.IsDecompressingTextures = isDecompressing;
                Check(device, file, isDecompressing ? $"{format} decompressed" : $"{format}", wrong);
            }
        }

        device.IsDecompressingTextures = false;
        return string.Join('\n', wrong.Take(20));
    }

    // Random levels: for BC7, blocks of every mode
    private static TextureFile CreateFile(TextureFileFormat format, RandomNumbers random)
    {
        var levelCount = TextureFile.GetLevelCount(Width, Height);
        var length = Enumerable.Range(0, levelCount)
            .Select(level => TextureFile.GetLevelSize(Width, Height, level))
            .Sum(size => TextureFile.GetLevelLength(format, size.Width, size.Height));
        var levels = new byte[length];
        random.NextBytes(levels);
        return new TextureFile(format, Width, Height, levelCount, levels);
    }

    private static void Check(
        GpuDevice device,
        TextureFile file,
        string name,
        List<string> wrong)
    {
        using var stream = new MemoryStream();
        file.Write(stream);
        if (!device.TryCreateTexture(name, stream.ToArray(), out var texture))
        {
            wrong.Add($"{name}: it wasn't created");
            return;
        }

        using (texture)
        {
            var format = TextureDecoder.GetDecompressedFormat(file.Format);
            var channelCount = TextureFile.GetLevelLength(format, 1, 1);
            // GPUs can compute the values between BC4's endpoints with less precision: Macs with Apple's chips are up to 2 from them
            var tolerance = file.Format is TextureFileFormat.Bc4 or TextureFileFormat.Bc5 && !device.IsDecompressingTextures ? 2 : 0;
            for (var level = 0; level < file.LevelCount; level++)
            {
                var (width, height) = file.GetLevelSize(level);
                var expected = new byte[TextureFile.GetLevelLength(format, width, height)];
                if (file.IsCompressed)
                {
                    TextureDecoder.Decompress(file.Format, width, height, file.GetLevel(level).Span, expected);
                }
                else
                {
                    file.GetLevel(level).Span.CopyTo(expected);
                }

                var pixels = Download(device, texture, level, width, height);
                for (var i = 0; i < width * height * channelCount; i++)
                {
                    var actual = pixels[((i / channelCount) * 4) + (i % channelCount)];
                    if (Math.Abs(actual - expected[i]) > tolerance)
                    {
                        wrong.Add($"{name}, level {level}, pixel {i / channelCount}, channel {i % channelCount}: {actual} on the GPU, {expected[i]} on the CPU");
                    }
                }
            }
        }
    }

    // A level of the texture, drawn into an uncompressed one with red, green, blue and alpha
    private static byte[] Download(
        GpuDevice device,
        GpuTexture texture,
        int level,
        int width,
        int height)
    {
        using var options = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = GpuTextureUsages.ColorRenderTarget,
            Width = width,
            Height = height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        if (!device.TryCreateTexture(options, out var target) || !device.TryCreateDownloadTransferBuffer(width * height * 4, out var transferBuffer))
        {
            throw new InvalidOperationException("Creating what a texture is downloaded with failed.");
        }

        using (target)
        using (transferBuffer)
        {
            var commandBuffer = device.GetCommandBuffer();
            commandBuffer.BlitTexture(new GpuBlitInfo
            {
                Source = new GpuBlitInfoTextureRegion { Texture = texture, MipMapLevel = level, Bounds = new Rectangle(0, 0, width, height) },
                Destination = new GpuBlitInfoTextureRegion { Texture = target, Bounds = new Rectangle(0, 0, width, height) },
                LoadOperation = GpuRenderTargetLoadOperation.DontCare,
                FilterMode = GpuSamplerFilterMode.Nearest
            });
            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.DownloadFromTexture(new GpuTextureLocation { Texture = target }, width, height, transferBuffer);
                copyPass.End();
            }

            if (!commandBuffer.TrySubmitWithFence(out var fence))
            {
                throw new InvalidOperationException("Submitting the download failed.");
            }

            using (fence)
            {
                if (!fence.TryWait())
                {
                    throw new InvalidOperationException("Waiting for the download failed.");
                }
            }

            var pixels = transferBuffer.MapAsSpan().ToArray();
            transferBuffer.Unmap();
            return pixels;
        }
    }
}
