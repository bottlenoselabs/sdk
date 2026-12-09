// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.IO.Compression;
using System.Text;

namespace bottlenoselabs.DnaEngine.Text;

internal sealed record FontFile(
    float DistanceRange,
    float Size,
    int AtlasWidth,
    int AtlasHeight,
    IReadOnlyList<FontFile.Glyph> Glyphs,
    ReadOnlyMemory<byte> Font,
    ReadOnlyMemory<byte> AtlasPixels)
{
    public const string Extension = ".font";

    public const int Version = 2;

    private const int BytesPerPixel = 4;
    private const int MaximumAtlasSize = 16384;

    private static ReadOnlySpan<byte> Magic => "FONT"u8;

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

    internal sealed record Glyph(
        int Index,
        int Character,
        Bounds PlaneBounds,
        Bounds AtlasBounds);

    internal readonly record struct Bounds(
        float Left,
        float Top,
        float Right,
        float Bottom)
    {
        public bool IsEmpty => Right <= Left || Bottom <= Top;
    }
}
