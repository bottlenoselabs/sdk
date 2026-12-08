// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.IO.Compression;
using System.Text;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A cooked texture, a <c>.texture</c> file: an image in a format that GPUs read as it is, usually compressed, with its mipmaps.
///     Assetyard writes them and DNA Engine reads them, both with this source file, so it uses nothing else of either.
/// </summary>
/// <remarks>
///     <para>
///         Little-endian: "TXTR", <see cref="Version" />, the <see cref="TextureFileFormat" />, the width and height, the number of levels,
///         and the length of the levels, compressed with zlib, and those bytes. Numbers have 4 bytes.
///     </para>
///     <para>
///         The levels follow each other from the largest, the image itself, to the smallest mipmap. Each is half as wide and high as the one
///         before, rounded down, and at least 1 pixel. A level's rows are from the top. A compressed level is rows of blocks of 4 by 4
///         pixels, with whole blocks at its right and bottom edges; the width and height of the largest are multiples of 4, as Direct3D 12
///         needs.
///     </para>
/// </remarks>
/// <param name="Format">How the pixels are stored.</param>
/// <param name="Width">The width of the image, the largest level, in pixels.</param>
/// <param name="Height">The height of the image, the largest level, in pixels.</param>
/// <param name="LevelCount">The number of levels: 1 for the image without mipmaps.</param>
/// <param name="Levels">The levels, one after the other from the largest.</param>
internal sealed record TextureFile(
    TextureFileFormat Format,
    int Width,
    int Height,
    int LevelCount,
    ReadOnlyMemory<byte> Levels)
{
    /// <summary>
    ///     The extension of cooked textures.
    /// </summary>
    public const string Extension = ".texture";

    /// <summary>
    ///     Change it when what's in the file changes, so a game says that its textures must be cooked again instead of misreading them.
    /// </summary>
    public const int Version = 1;

    /// <summary>
    ///     The largest width and height: what every GPU that SDL supports can have.
    /// </summary>
    public const int MaximumSize = 16384;

    /// <summary>
    ///     The width and height of a block of a compressed format.
    /// </summary>
    public const int BlockSize = 4;

    /// <summary>
    ///     The glTF extension of a texture whose image is a cooked texture, as KHR_texture_basisu's is for a KTX2 image: the texture has
    ///     the image's index in <c>"extensions": { "DNAENGINE_texture": { "source": 0 } }</c>, in place of <c>"source"</c>. Assetyard
    ///     compresses the textures of models with it, and DNA Engine reads them; other programs can't.
    /// </summary>
    public const string GltfExtension = "DNAENGINE_texture";

    /// <summary>
    ///     The media type, glTF's <c>"mimeType"</c>, of an image that's a cooked texture.
    /// </summary>
    public const string GltfMediaType = "image/vnd.dnaengine.texture";

    private static ReadOnlySpan<byte> Magic => "TXTR"u8;

    /// <summary>
    ///     Gets whether the image is compressed, in blocks of 4 by 4 pixels.
    /// </summary>
    public bool IsCompressed => IsCompressedFormat(Format);

    /// <summary>
    ///     Reads a file. Throws <see cref="InvalidDataException" /> when it isn't one, is damaged, or has another version.
    /// </summary>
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

    /// <summary>
    ///     Gets the number of levels that an image has with all of its mipmaps, down to 1 by 1 pixel.
    /// </summary>
    public static int GetLevelCount(int width, int height)
    {
        // In full: the engine has System.Numerics in its global usings, and Assetyard doesn't
        return System.Numerics.BitOperations.Log2((uint)Math.Max(width, height)) + 1;
    }

    /// <summary>
    ///     Gets the width and height of a level in pixels.
    /// </summary>
    public static (int Width, int Height) GetLevelSize(
        int width,
        int height,
        int level)
    {
        return (Math.Max(1, width >> level), Math.Max(1, height >> level));
    }

    /// <summary>
    ///     Gets the number of bytes that a level of this width and height has.
    /// </summary>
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

    /// <summary>
    ///     Gets whether a format is compressed, in blocks of 4 by 4 pixels.
    /// </summary>
    public static bool IsCompressedFormat(TextureFileFormat format)
    {
        return format is TextureFileFormat.Bc4 or TextureFileFormat.Bc5 or TextureFileFormat.Bc7 or TextureFileFormat.Bc7Srgb;
    }

    /// <summary>
    ///     Gets the width and height of a level in pixels.
    /// </summary>
    public (int Width, int Height) GetLevelSize(int level)
    {
        return GetLevelSize(Width, Height, level);
    }

    /// <summary>
    ///     Gets the bytes of a level.
    /// </summary>
    public ReadOnlyMemory<byte> GetLevel(int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(level, LevelCount);
        var start = GetLevelsLength(Format, Width, Height, level);
        var (width, height) = GetLevelSize(level);
        return Levels.Slice(start, GetLevelLength(Format, width, height));
    }

    /// <summary>
    ///     Writes the file.
    /// </summary>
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

    // All of the levels, and nothing after them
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
            // zlib's, for data that isn't zlib's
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

/// <summary>
///     How the pixels of a <see cref="TextureFile" /> are stored, with the same values as SDL's SDL_GPUTextureFormat.
/// </summary>
internal enum TextureFileFormat
{
    /// <summary>
    ///     One value, in red, with a byte for each pixel.
    /// </summary>
    R8 = 2,

    /// <summary>
    ///     Red and green, a byte each, such as a normal map's X and Y.
    /// </summary>
    Rg8 = 3,

    /// <summary>
    ///     Red, green, blue and alpha, a byte each.
    /// </summary>
    Rgba8 = 4,

    /// <summary>
    ///     One value, in red, compressed with BC4: 8 bytes for each block of 4 by 4 pixels.
    /// </summary>
    Bc4 = 16,

    /// <summary>
    ///     Red and green, such as a normal map's X and Y, compressed with BC5: 16 bytes for each block of 4 by 4 pixels.
    /// </summary>
    Bc5 = 17,

    /// <summary>
    ///     Red, green, blue and alpha, compressed with BC7: 16 bytes for each block of 4 by 4 pixels.
    /// </summary>
    Bc7 = 18,

    /// <summary>
    ///     As <see cref="Rgba8" />, with colors in sRGB.
    /// </summary>
    Rgba8Srgb = 52,

    /// <summary>
    ///     As <see cref="Bc7" />, with colors in sRGB.
    /// </summary>
    Bc7Srgb = 57
}
