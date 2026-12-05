// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.IO.Compression;
using System.Text;

namespace bottlenoselabs.SDL.Ttf;

/// <summary>
///     A cooked font, a <c>.font</c> file: the font itself, for SDL_ttf to lay text out with, and an atlas of its glyphs as
///     multi-channel signed distance fields (MSDF), to draw them sharp at any size. Assetyard writes them and bottlenoselabs.SDL.Ttf
///     reads them, both with this source file, so it uses nothing else of either.
/// </summary>
/// <remarks>
///     <para>
///         Little-endian: "FONT", <see cref="Version" />, <see cref="DistanceRange" />, <see cref="Size" />, the atlas's width and
///         height, the number of glyphs, and each glyph's number, character and two bounds. Then the length of the font and its bytes, and the
///         length of the atlas's pixels, compressed with zlib, and those bytes. Numbers have 4 bytes.
///     </para>
///     <para>
///         The atlas's pixels are 8-bit RGBA, rows from the top. The median of red, green and blue is the distance to the glyph's
///         edge, with its corners kept sharp; alpha is the plain distance. Both are 0.5 on the edge, higher inside, and change by
///         1 over <see cref="DistanceRange" /> pixels of the atlas. Glyphs whose outlines overlap can't keep their corners
///         without flaws, so they have alpha's distance in all four channels.
///     </para>
/// </remarks>
/// <param name="DistanceRange">How many pixels of the atlas the distance goes from 0 to 1 over, across the edge.</param>
/// <param name="Size">How many pixels of the atlas an em is: the size the glyphs were drawn at.</param>
/// <param name="AtlasWidth">The atlas's width in pixels.</param>
/// <param name="AtlasHeight">The atlas's height in pixels.</param>
/// <param name="Glyphs">The glyphs in the atlas.</param>
/// <param name="Font">The font file that was cooked, such as a .ttf file.</param>
/// <param name="AtlasPixels">The atlas: <see cref="AtlasWidth" /> × <see cref="AtlasHeight" /> RGBA pixels.</param>
internal sealed record FontFile(
    float DistanceRange,
    float Size,
    int AtlasWidth,
    int AtlasHeight,
    IReadOnlyList<FontFile.Glyph> Glyphs,
    ReadOnlyMemory<byte> Font,
    ReadOnlyMemory<byte> AtlasPixels)
{
    /// <summary>
    ///     The extension of cooked fonts.
    /// </summary>
    public const string Extension = ".font";

    /// <summary>
    ///     Change it when what's in the file changes, so a game says that its fonts must be cooked again instead of misreading them.
    /// </summary>
    public const int Version = 2;

    private const int BytesPerPixel = 4;
    private const int MaximumAtlasSize = 16384;

    private static ReadOnlySpan<byte> Magic => "FONT"u8;

    /// <summary>
    ///     Reads a file. Throws <see cref="InvalidDataException" /> when it isn't one, is damaged, or has another version.
    /// </summary>
    public static FontFile Read(byte[] data)
    {
        if (!data.AsSpan().StartsWith(Magic))
        {
            throw new InvalidDataException("It isn't a cooked font.");
        }

        try
        {
            using var reader = new BinaryReader(new MemoryStream(data, writable: false), Encoding.UTF8);
            reader.BaseStream.Position = Magic.Length;
            var version = reader.ReadInt32();
            if (version != Version)
            {
                throw new InvalidDataException(
                    $"It's a cooked font of version {version}, and this game reads version {Version}. Use Assetyard and the game engine in the same version, and cook it again.");
            }

            var distanceRange = reader.ReadSingle();
            var size = reader.ReadSingle();
            var atlasWidth = ReadCount(reader, MaximumAtlasSize);
            var atlasHeight = ReadCount(reader, MaximumAtlasSize);
            var glyphs = new Glyph[ReadCount(reader, data.Length)];
            for (var i = 0; i < glyphs.Length; i++)
            {
                glyphs[i] = new Glyph(reader.ReadInt32(), reader.ReadInt32(), ReadBounds(reader), ReadBounds(reader));
            }

            var font = ReadBytes(reader, data);
            var pixels = new byte[atlasWidth * atlasHeight * BytesPerPixel];
            using (var compressed = new ZLibStream(new MemoryStream(ReadBytes(reader, data).ToArray()), CompressionMode.Decompress))
            {
                compressed.ReadExactly(pixels);
            }

            return new FontFile(distanceRange, size, atlasWidth, atlasHeight, glyphs, font, pixels);
        }
        catch (Exception exception) when (exception is EndOfStreamException or FormatException)
        {
            throw new InvalidDataException("The cooked font is damaged.", exception);
        }
    }

    /// <summary>
    ///     Writes the file.
    /// </summary>
    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(DistanceRange);
        writer.Write(Size);
        writer.Write(AtlasWidth);
        writer.Write(AtlasHeight);
        writer.Write(Glyphs.Count);
        foreach (var glyph in Glyphs)
        {
            writer.Write(glyph.Index);
            writer.Write(glyph.Character);
            WriteBounds(writer, glyph.PlaneBounds);
            WriteBounds(writer, glyph.AtlasBounds);
        }

        writer.Write(Font.Length);
        writer.Write(Font.Span);
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            zlib.Write(AtlasPixels.Span);
        }

        writer.Write((int)compressed.Length);
        writer.Write(compressed.GetBuffer().AsSpan(0, (int)compressed.Length));
    }

    private static Bounds ReadBounds(BinaryReader reader)
    {
        // In the order they're written
        return new Bounds(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }

    private static void WriteBounds(BinaryWriter writer, Bounds bounds)
    {
        writer.Write(bounds.Left);
        writer.Write(bounds.Top);
        writer.Write(bounds.Right);
        writer.Write(bounds.Bottom);
    }

    private static ReadOnlyMemory<byte> ReadBytes(BinaryReader reader, byte[] data)
    {
        var length = ReadCount(reader, data.Length);
        var start = (int)reader.BaseStream.Position;
        if (length > data.Length - start)
        {
            throw new EndOfStreamException();
        }

        reader.BaseStream.Position = start + length;
        return data.AsMemory(start, length);
    }

    private static int ReadCount(BinaryReader reader, int maximum)
    {
        var count = reader.ReadInt32();
        return count >= 0 && count <= maximum ? count : throw new FormatException();
    }

    /// <summary>
    ///     One glyph of the font, by its number in the font, which is what SDL_ttf lays text out with. Glyphs with nothing to draw,
    ///     such as a space, have empty bounds.
    /// </summary>
    /// <param name="Index">Its number in the font.</param>
    /// <param name="Character">
    ///     A Unicode character that the font draws with it, to get its size from SDL_ttf, which only gives it by character. Glyph 0, for
    ///     the characters that the font doesn't have, has one of those.
    /// </param>
    /// <param name="PlaneBounds">
    ///     The rectangle to draw it in, in ems from where it's placed on the baseline, with y down. It's larger than the glyph, by
    ///     half of <see cref="DistanceRange" /> on each side, so the distance can fade out around it.
    /// </param>
    /// <param name="AtlasBounds">Its rectangle in the atlas, in pixels from the top left corner.</param>
    internal sealed record Glyph(
        int Index,
        int Character,
        Bounds PlaneBounds,
        Bounds AtlasBounds);

    /// <summary>
    ///     The edges of a rectangle, with y down.
    /// </summary>
    internal readonly record struct Bounds(
        float Left,
        float Top,
        float Right,
        float Bottom)
    {
        /// <summary>
        ///     Gets whether it has no area.
        /// </summary>
        public bool IsEmpty => Right <= Left || Bottom <= Top;
    }
}
