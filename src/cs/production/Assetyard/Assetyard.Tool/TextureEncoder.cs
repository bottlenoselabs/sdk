// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Makes textures from images: in the format for what the image holds, compressed or not, with mipmaps or not. bc7enc compresses
///     them, in strips of rows, several at once: it compresses each block of 4 by 4 pixels on its own, so the strips together are the
///     same as the whole image at once.
/// </summary>
internal static class TextureEncoder
{
    // About how many pixels each bc7enc compresses: enough that starting it takes little of the time, and few enough that a large image
    // is several strips
    private const int StripPixelCount = 256 * 1024;

    // How many bc7enc run at once, for all textures together: each uses one core
    private static readonly SemaphoreSlim EncoderSlots = new(Environment.ProcessorCount);

    /// <summary>
    ///     Gets the format of the texture of an image that holds <paramref name="kind" />.
    /// </summary>
    public static TextureFileFormat GetFormat(TextureKind kind, bool isCompressed)
    {
        return kind switch
        {
            TextureKind.Color => isCompressed ? TextureFileFormat.Bc7Srgb : TextureFileFormat.Rgba8Srgb,
            TextureKind.Data => isCompressed ? TextureFileFormat.Bc7 : TextureFileFormat.Rgba8,
            TextureKind.Normal => isCompressed ? TextureFileFormat.Bc5 : TextureFileFormat.Rg8,
            _ => isCompressed ? TextureFileFormat.Bc4 : TextureFileFormat.R8
        };
    }

    /// <summary>
    ///     Gets whether an image of this width and height can be compressed: a compressed texture is blocks of 4 by 4 pixels, and Direct3D
    ///     12 needs the image to be whole blocks.
    /// </summary>
    public static bool IsCompressible(int width, int height)
    {
        return width % TextureFile.BlockSize == 0 && height % TextureFile.BlockSize == 0;
    }

    /// <summary>
    ///     Makes a texture from an image.
    /// </summary>
    /// <param name="kind">What the image holds.</param>
    /// <param name="isCompressed">Whether to compress it, which needs <see cref="IsCompressible" />.</param>
    /// <param name="hasMipmaps">Whether to make its mipmaps.</param>
    /// <param name="width">The image's width in pixels.</param>
    /// <param name="height">The image's height in pixels.</param>
    /// <param name="pixels">The image: red, green, blue and alpha for each pixel, from the top left.</param>
    /// <param name="error">Why it failed, with each line indented by two spaces; or null.</param>
    /// <returns>The texture, or null when compressing it failed.</returns>
    public static TextureFile? Encode(
        TextureKind kind,
        bool isCompressed,
        bool hasMipmaps,
        int width,
        int height,
        byte[] pixels,
        out string? error)
    {
        error = null;
        var format = GetFormat(kind, isCompressed);
        var levels = new List<Level> { new(width, height, pixels, 0) };
        var levelCount = hasMipmaps ? TextureFile.GetLevelCount(width, height) : 1;
        var length = TextureFile.GetLevelLength(format, width, height);
        while (levels.Count < levelCount)
        {
            var previous = levels[^1];
            var (nextWidth, nextHeight) = Mipmaps.GetNextSize(previous.Width, previous.Height);
            levels.Add(new Level(nextWidth, nextHeight, Mipmaps.Halve(previous.Pixels, previous.Width, previous.Height, kind), length));
            length += TextureFile.GetLevelLength(format, nextWidth, nextHeight);
        }

        var data = new byte[length];
        if (!isCompressed)
        {
            foreach (var level in levels)
            {
                CopyChannels(format, level.Pixels, data.AsSpan(level.Offset));
            }
        }
        else if (!TryCompress(format, levels, data, out error))
        {
            return null;
        }

        return new TextureFile(format, width, height, levelCount, data);
    }

    // Only the channels that the format has
    private static void CopyChannels(
        TextureFileFormat format,
        ReadOnlySpan<byte> pixels,
        Span<byte> destination)
    {
        var channelCount = format switch
        {
            TextureFileFormat.R8 => 1,
            TextureFileFormat.Rg8 => 2,
            _ => 4
        };
        var pixelCount = pixels.Length / 4;
        for (var i = 0; i < pixelCount; i++)
        {
            pixels.Slice(i * 4, channelCount).CopyTo(destination[(i * channelCount)..]);
        }
    }

    private static bool TryCompress(
        TextureFileFormat format,
        List<Level> levels,
        byte[] data,
        out string? error)
    {
        var tool = Bc7Enc.Path;
        if (tool == null)
        {
            error = "  Compressing a texture needs bc7enc";
            return false;
        }

        var strips = levels.SelectMany((level, index) => GetStrips(format, level, index)).ToList();
        var errors = new ConcurrentBag<string>();
        var temporaryFolder = Directory.CreateTempSubdirectory("assetyard-");
        try
        {
            Parallel.ForEach(strips, strip =>
            {
                var stripError = Compress(tool, format, levels[strip.Level], strip, temporaryFolder.FullName, data);
                if (stripError != null)
                {
                    errors.Add(stripError);
                }
            });
        }
        finally
        {
            temporaryFolder.Delete(recursive: true);
        }

        // One is enough: they're usually all the same
        error = errors.IsEmpty ? null : errors.First();
        return error == null;
    }

    // Rows of a level, from Y: a whole number of blocks high, except the last, which ends with the level
    private static IEnumerable<Strip> GetStrips(
        TextureFileFormat format,
        Level level,
        int index)
    {
        var rowCount = Math.Max(TextureFile.BlockSize, StripPixelCount / level.Width / TextureFile.BlockSize * TextureFile.BlockSize);
        var blockRowLength = TextureFile.GetLevelLength(format, level.Width, TextureFile.BlockSize);
        for (var y = 0; y < level.Height; y += rowCount)
        {
            var offset = level.Offset + (y / TextureFile.BlockSize * blockRowLength);
            yield return new Strip(index, y, Math.Min(rowCount, level.Height - y), offset);
        }
    }

    // Writes the strip as a PNG image, has bc7enc compress it into a DDS file, and copies the blocks from that. Returns why it failed, or null
    private static string? Compress(
        string tool,
        TextureFileFormat format,
        Level level,
        Strip strip,
        string temporaryFolder,
        byte[] data)
    {
        var name = Path.Combine(temporaryFolder, $"{strip.Level}-{strip.Y}");
        var imagePath = name + ".png";
        var compressedPath = name + ".dds";
        var rowLength = level.Width * 4;
        using (var image = File.Create(imagePath))
        {
            Png.Write(image, level.Width, strip.Height, level.Pixels.AsSpan(strip.Y * rowLength, strip.Height * rowLength));
        }

        string[] formatArguments = format switch
        {
            // With weights for how much each color matters to the eye, for colors that are seen
            TextureFileFormat.Bc7Srgb => ["-s"],
            TextureFileFormat.Bc5 => ["-5"],
            TextureFileFormat.Bc4 => ["-4"],
            _ => []
        };
        // Quietly, and without a PNG image of the result
        string[] arguments = [.. formatArguments, "-q", "-g", imagePath, compressedPath];
        bool isSuccess;
        string output;
        string errors;
        EncoderSlots.Wait();
        try
        {
            (isSuccess, output, errors) = Tool.Run(tool, arguments);
        }
        finally
        {
            EncoderSlots.Release();
        }

        if (!isSuccess || !File.Exists(compressedPath))
        {
            var message = string.Join(Environment.NewLine, $"{output}\n{errors}".Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0));
            return Indent(message.Length > 0 ? message : "bc7enc stopped without an error message");
        }

        var expectedLength = TextureFile.GetLevelLength(format, level.Width, strip.Height);
        var blocks = ReadBlocks(File.ReadAllBytes(compressedPath));
        if (blocks.Length != expectedLength)
        {
            return $"  bc7enc wrote {blocks.Length} bytes of blocks for {level.Width} by {strip.Height} pixels, and not {expectedLength}";
        }

        blocks.CopyTo(data.AsSpan(strip.Offset));
        return null;
    }

    // A DDS file: "DDS ", a header of 124 bytes, and one of 20 more when its format is a DXGI_FORMAT ("DX10" where the header has the
    // format's four letters); then the blocks, in rows from the top
    private static ReadOnlySpan<byte> ReadBlocks(byte[] file)
    {
        const int headerLength = 4 + 124;
        const int formatOffset = 84;
        if (file.Length < headerLength || !file.AsSpan(0, 4).SequenceEqual("DDS "u8))
        {
            return [];
        }

        var start = file.AsSpan(formatOffset, 4).SequenceEqual("DX10"u8) ? headerLength + 20 : headerLength;
        return file.Length >= start ? file.AsSpan(start) : [];
    }

    private static string Indent(string text)
    {
        return string.Join(Environment.NewLine, text.Split(Environment.NewLine).Select(line => "  " + line));
    }

    // One level of the texture: its size, pixels, and where it starts in the texture's data
    private sealed record Level(
        int Width,
        int Height,
        byte[] Pixels,
        int Offset);

    // Rows of a level that one bc7enc compresses, and where their blocks go in the texture's data
    private readonly record struct Strip(
        int Level,
        int Y,
        int Height,
        int Offset);
}
