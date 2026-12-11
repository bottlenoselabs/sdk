// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace bottlenoselabs.DnaEngine.Text;

internal sealed record FontFile(
    float DistanceRange,
    float Size,
    float CapHeight,
    float XHeight,
    int AtlasWidth,
    int AtlasHeight,
    IReadOnlyList<FontFile.Glyph> Glyphs,
    IReadOnlyList<FontFile.CharacterRange> Characters,
    ReadOnlyMemory<byte> Font,
    ReadOnlyMemory<byte> AtlasPixels)
{
    public const string Extension = ".font";

    public const int Version = 5;

    public const int LayoutSize = 1024;

    public const int NoCharacter = -1;

    private const int BytesPerPixel = 4;
    private const int MaximumAtlasSize = 16384;
    private const int MaximumCharacter = 0x10FFFF;

    private const string Damaged = "The cooked font is damaged.";

    private static ReadOnlySpan<byte> Magic => "FONT"u8;

    public static bool TryRead(
        ReadOnlyMemory<byte> data,
        [NotNullWhen(true)] out FontFile? file,
        [NotNullWhen(false)] out string? error)
    {
        file = null;
        if (!data.Span.StartsWith(Magic))
        {
            error = "It isn't a cooked font.";
            return false;
        }

        error = Damaged;
        var reader = new CookedFileReader(data, Magic.Length);
        if (!reader.TryReadInt32(out var version))
        {
            return false;
        }

        if (version != Version)
        {
            error = $"It's a cooked font of version {version}, and this game reads version {Version}. Use Assetyard and the game engine in the same version, and cook it again.";
            return false;
        }

        if (!reader.TryReadSingle(out var distanceRange) ||
            !reader.TryReadSingle(out var size) ||
            !TryReadHeight(ref reader, out var capHeight) ||
            !TryReadHeight(ref reader, out var xHeight) ||
            !reader.TryReadCount(MaximumAtlasSize, out var atlasWidth) ||
            !reader.TryReadCount(MaximumAtlasSize, out var atlasHeight) ||
            !reader.TryReadCount(reader.Remaining, out var glyphCount))
        {
            return false;
        }

        var glyphs = new Glyph[glyphCount];
        for (var i = 0; i < glyphs.Length; i++)
        {
            if (!reader.TryReadInt32(out var index) ||
                !reader.TryReadInt32(out var character) ||
                character is < NoCharacter or > MaximumCharacter ||
                !TryReadBitmapOffset(ref reader, character, out var bitmapOffset) ||
                !TryReadBounds(ref reader, out var planeBounds) ||
                !TryReadBounds(ref reader, out var atlasBounds))
            {
                return false;
            }

            glyphs[i] = new Glyph(index, character, bitmapOffset, planeBounds, atlasBounds);
        }

        if (!TryReadCharacters(ref reader, out var characters))
        {
            return false;
        }

        if (!reader.TryReadBytes(out var font) || !reader.TryReadBytes(out var compressedPixels))
        {
            return false;
        }

        var pixels = new byte[atlasWidth * atlasHeight * BytesPerPixel];
        if (!TryDecompress(compressedPixels, pixels))
        {
            return false;
        }

        file = new FontFile(distanceRange, size, capHeight, xHeight, atlasWidth, atlasHeight, glyphs, characters, font, pixels);
        error = null;
        return true;
    }

    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(DistanceRange);
        writer.Write(Size);
        writer.Write(CapHeight);
        writer.Write(XHeight);
        writer.Write(AtlasWidth);
        writer.Write(AtlasHeight);
        writer.Write(Glyphs.Count);
        foreach (var glyph in Glyphs)
        {
            writer.Write(glyph.Index);
            writer.Write(glyph.Character);
            if (glyph.Character == NoCharacter)
            {
                writer.Write(glyph.BitmapOffset.Left);
                writer.Write(glyph.BitmapOffset.Top);
            }

            WriteBounds(writer, glyph.PlaneBounds);
            WriteBounds(writer, glyph.AtlasBounds);
        }

        writer.Write(Characters.Count);
        foreach (var range in Characters)
        {
            writer.Write(range.First);
            writer.Write(range.Last);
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

    private static bool TryReadCharacters(ref CookedFileReader reader, [NotNullWhen(true)] out CharacterRange[]? characters)
    {
        characters = null;
        if (!reader.TryReadCount(reader.Remaining, out var count))
        {
            return false;
        }

        var ranges = new CharacterRange[count];
        var previousLast = -1;
        for (var i = 0; i < ranges.Length; i++)
        {
            if (!reader.TryReadInt32(out var first) ||
                !reader.TryReadInt32(out var last) ||
                first <= previousLast ||
                last < first ||
                last > MaximumCharacter)
            {
                return false;
            }

            ranges[i] = new CharacterRange(first, last);
            previousLast = last;
        }

        characters = ranges;
        return true;
    }

    private static bool TryReadHeight(ref CookedFileReader reader, out float height)
    {
        return reader.TryReadSingle(out height) && float.IsFinite(height) && height >= 0;
    }

    private static bool TryReadBitmapOffset(
        ref CookedFileReader reader,
        int character,
        out BitmapOffset bitmapOffset)
    {
        bitmapOffset = default;
        if (character != NoCharacter)
        {
            return true;
        }

        var isRead = reader.TryReadInt32(out var left) & reader.TryReadInt32(out var top);
        bitmapOffset = new BitmapOffset(left, top);
        return isRead;
    }

    private static bool TryReadBounds(ref CookedFileReader reader, out Bounds bounds)
    {
        var isRead = reader.TryReadSingle(out var left) &
                     reader.TryReadSingle(out var top) &
                     reader.TryReadSingle(out var right) &
                     reader.TryReadSingle(out var bottom);
        bounds = new Bounds(left, top, right, bottom);
        return isRead;
    }

    private static void WriteBounds(BinaryWriter writer, Bounds bounds)
    {
        writer.Write(bounds.Left);
        writer.Write(bounds.Top);
        writer.Write(bounds.Right);
        writer.Write(bounds.Bottom);
    }

    private static bool TryDecompress(ReadOnlyMemory<byte> compressed, byte[] pixels)
    {
        var bytes = MemoryMarshal.TryGetArray(compressed, out var segment) ? segment : new ArraySegment<byte>(compressed.ToArray());
        try
        {
            using var stream = new ZLibStream(new MemoryStream(bytes.Array!, bytes.Offset, bytes.Count, writable: false), CompressionMode.Decompress);
            return stream.ReadAtLeast(pixels, pixels.Length, throwOnEndOfStream: false) == pixels.Length;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    internal sealed record Glyph(
        int Index,
        int Character,
        BitmapOffset BitmapOffset,
        Bounds PlaneBounds,
        Bounds AtlasBounds);

    internal readonly record struct BitmapOffset(
        int Left,
        int Top);

    internal readonly record struct CharacterRange(
        int First,
        int Last);

    internal readonly record struct Bounds(
        float Left,
        float Top,
        float Right,
        float Bottom)
    {
        public bool IsEmpty => Right <= Left || Bottom <= Top;
    }
}
