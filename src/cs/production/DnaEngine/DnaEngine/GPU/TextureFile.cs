// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.IO.Compression;
using System.Text;

namespace bottlenoselabs.DnaEngine;

internal sealed record TextureFile(
    TextureFileFormat Format,
    int Width,
    int Height,
    int LevelCount,
    ReadOnlyMemory<byte> Levels)
{
    public const string Extension = ".texture";

    public const int Version = 1;

    public const int MaximumSize = 16384;

    public const int BlockSize = 4;

    public const string GltfExtension = "DNAENGINE_texture";

    public const string GltfMediaType = "image/vnd.dnaengine.texture";

    private static ReadOnlySpan<byte> Magic => "TXTR"u8;

    public bool IsCompressed => IsCompressedFormat(Format);

    public static TextureFile Read(byte[] data)
    {
        if (!data.AsSpan().StartsWith(Magic))
        {
            throw new InvalidDataException("It isn't a cooked texture.");
        }

        try
        {
            using var reader = new BinaryReader(new MemoryStream(data, writable: false), Encoding.UTF8);
            reader.BaseStream.Position = Magic.Length;
            var version = reader.ReadInt32();
            if (version != Version)
            {
                throw new InvalidDataException(
                    $"It's a cooked texture of version {version}, and this game reads version {Version}. Use Assetyard and the game engine in the same version, and cook it again.");
            }

            var format = (TextureFileFormat)reader.ReadInt32();
            if (!Enum.IsDefined(format))
            {
                throw new FormatException();
            }

            var width = ReadCount(reader, MaximumSize);
            var height = ReadCount(reader, MaximumSize);
            var isWholeBlocks = width % BlockSize == 0 && height % BlockSize == 0;
            if (width == 0 || height == 0 || (IsCompressedFormat(format) && !isWholeBlocks))
            {
                throw new FormatException();
            }

            var levelCount = ReadCount(reader, GetLevelCount(width, height));
            if (levelCount == 0)
            {
                throw new FormatException();
            }

            var compressedLength = reader.ReadInt32();
            var start = (int)reader.BaseStream.Position;
            if (compressedLength < 0 || compressedLength > data.Length - start)
            {
                throw new FormatException();
            }

            var levels = new byte[GetLevelsLength(format, width, height, levelCount)];
            Decompress(data, start, compressedLength, levels);
            return new TextureFile(format, width, height, levelCount, levels);
        }
        catch (Exception exception) when (exception is EndOfStreamException or FormatException)
        {
            throw new InvalidDataException("The cooked texture is damaged.", exception);
        }
    }

    public static int GetLevelCount(int width, int height)
    {
        return System.Numerics.BitOperations.Log2((uint)Math.Max(width, height)) + 1;
    }

    public static (int Width, int Height) GetLevelSize(
        int width,
        int height,
        int level)
    {
        return (Math.Max(1, width >> level), Math.Max(1, height >> level));
    }

    public static int GetLevelLength(
        TextureFileFormat format,
        int width,
        int height)
    {
        return format switch
        {
            TextureFileFormat.R8 => width * height,
            TextureFileFormat.Rg8 => width * height * 2,
            TextureFileFormat.Rgba8 or TextureFileFormat.Rgba8Srgb => width * height * 4,
            TextureFileFormat.Bc4 => GetBlockCount(width, height) * 8,
            TextureFileFormat.Bc5 or TextureFileFormat.Bc7 or TextureFileFormat.Bc7Srgb => GetBlockCount(width, height) * 16,
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
        };
    }

    public static bool IsCompressedFormat(TextureFileFormat format)
    {
        return format is TextureFileFormat.Bc4 or TextureFileFormat.Bc5 or TextureFileFormat.Bc7 or TextureFileFormat.Bc7Srgb;
    }

    public (int Width, int Height) GetLevelSize(int level)
    {
        return GetLevelSize(Width, Height, level);
    }

    public ReadOnlyMemory<byte> GetLevel(int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(level, LevelCount);
        var start = GetLevelsLength(Format, Width, Height, level);
        var (width, height) = GetLevelSize(level);
        return Levels.Slice(start, GetLevelLength(Format, width, height));
    }

    public void Write(Stream stream)
    {
        if (Levels.Length != GetLevelsLength(Format, Width, Height, LevelCount))
        {
            throw new InvalidOperationException($"The levels have {Levels.Length} bytes, and not the {GetLevelsLength(Format, Width, Height, LevelCount)} of their format and size.");
        }

        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write((int)Format);
        writer.Write(Width);
        writer.Write(Height);
        writer.Write(LevelCount);
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            zlib.Write(Levels.Span);
        }

        writer.Write((int)compressed.Length);
        writer.Write(compressed.GetBuffer().AsSpan(0, (int)compressed.Length));
    }

    private static void Decompress(
        byte[] data,
        int start,
        int length,
        byte[] levels)
    {
        try
        {
            using var stream = new ZLibStream(new MemoryStream(data, start, length, writable: false), CompressionMode.Decompress);
            stream.ReadExactly(levels);
            if (stream.ReadByte() != -1)
            {
                throw new FormatException();
            }
        }
        catch (InvalidDataException exception)
        {
            throw new FormatException(exception.Message, exception);
        }
    }

    private static int GetLevelsLength(
        TextureFileFormat format,
        int width,
        int height,
        int levelCount)
    {
        var length = 0;
        for (var level = 0; level < levelCount; level++)
        {
            var size = GetLevelSize(width, height, level);
            length = checked(length + GetLevelLength(format, size.Width, size.Height));
        }

        return length;
    }

    private static int GetBlockCount(int width, int height)
    {
        return ((width + BlockSize - 1) / BlockSize) * ((height + BlockSize - 1) / BlockSize);
    }

    private static int ReadCount(BinaryReader reader, int maximum)
    {
        var count = reader.ReadInt32();
        return count >= 0 && count <= maximum ? count : throw new FormatException();
    }
}

internal enum TextureFileFormat
{
    R8 = 2,

    Rg8 = 3,

    Rgba8 = 4,

    Bc4 = 16,

    Bc5 = 17,

    Bc7 = 18,

    Rgba8Srgb = 52,

    Bc7Srgb = 57
}
