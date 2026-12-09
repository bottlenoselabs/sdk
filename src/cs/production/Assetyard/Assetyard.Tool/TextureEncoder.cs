// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard;

internal static class TextureEncoder
{
    private const int StripPixelCount = 256 * 1024;

    private static readonly SemaphoreSlim EncoderSlots = new(Environment.ProcessorCount);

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

    public static bool IsCompressible(int width, int height)
    {
        return width % TextureFile.BlockSize == 0 && height % TextureFile.BlockSize == 0;
    }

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

        error = errors.IsEmpty ? null : errors.First();
        return error == null;
    }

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
            TextureFileFormat.Bc7Srgb => ["-s"],
            TextureFileFormat.Bc5 => ["-5"],
            TextureFileFormat.Bc4 => ["-4"],
            _ => []
        };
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

    private sealed record Level(
        int Width,
        int Height,
        byte[] Pixels,
        int Offset);

    private readonly record struct Strip(
        int Level,
        int Y,
        int Height,
        int Offset);
}
