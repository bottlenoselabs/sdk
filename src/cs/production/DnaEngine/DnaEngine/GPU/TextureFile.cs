// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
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

    private const string Damaged = "The cooked texture is damaged.";

    private const int HeaderLength = 28;

    public static bool TryRead(
        ReadOnlyMemory<byte> data,
        [NotNullWhen(true)] out TextureFile? file,
        [NotNullWhen(false)] out string? error)
    {
        file = null;
        var header = data.Span;
        if (!header.StartsWith(Magic))
        {
            error = "It isn't a cooked texture.";
            return false;
        }

        var version = header.Length >= 8 ? BinaryPrimitives.ReadInt32LittleEndian(header[4..]) : Version;
        if (version != Version)
        {
            error = $"It's a cooked texture of version {version}, and this game reads version {Version}. Use Assetyard and the game engine in the same version, and cook it again.";
            return false;
        }

        error = Damaged;
        if (header.Length < HeaderLength)
        {
            return false;
        }

        var format = (TextureFileFormat)BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
        var width = BinaryPrimitives.ReadInt32LittleEndian(header[12..]);
        var height = BinaryPrimitives.ReadInt32LittleEndian(header[16..]);
        var levelCount = BinaryPrimitives.ReadInt32LittleEndian(header[20..]);
        var compressedLength = BinaryPrimitives.ReadInt32LittleEndian(header[24..]);
        if (!Enum.IsDefined(format) ||
            width is < 1 or > MaximumSize ||
            height is < 1 or > MaximumSize ||
            (IsCompressedFormat(format) && (width % BlockSize != 0 || height % BlockSize != 0)) ||
            levelCount < 1 ||
            levelCount > GetLevelCount(width, height) ||
            compressedLength < 0 ||
            compressedLength > data.Length - HeaderLength)
        {
            return false;
        }

        var levels = new byte[GetLevelsLength(format, width, height, levelCount)];
        if (!TryDecompress(data.Slice(HeaderLength, compressedLength), levels))
        {
            return false;
        }

        file = new TextureFile(format, width, height, levelCount, levels);
        error = null;
        return true;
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

    public static int GetLevelsLength(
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

    private static bool TryDecompress(ReadOnlyMemory<byte> compressed, byte[] levels)
    {
        var bytes = System.Runtime.InteropServices.MemoryMarshal.TryGetArray(compressed, out var segment) ? segment : new ArraySegment<byte>(compressed.ToArray());
        try
        {
            using var stream = new ZLibStream(new MemoryStream(bytes.Array!, bytes.Offset, bytes.Count, writable: false), CompressionMode.Decompress);
            return stream.ReadAtLeast(levels, levels.Length, throwOnEndOfStream: false) == levels.Length && stream.ReadByte() == -1;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static int GetBlockCount(int width, int height)
    {
        return ((width + BlockSize - 1) / BlockSize) * ((height + BlockSize - 1) / BlockSize);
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
