// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Reads which glyph a TrueType or OpenType font has for each Unicode character: its <c>cmap</c> table. Fonts are cooked by
///     their glyphs' numbers, which is what SDL_ttf lays text out with, but game developers choose them by their characters.
/// </summary>
/// <remarks>
///     The format is in <see href="https://learn.microsoft.com/typography/opentype/spec/cmap">the OpenType specification</see>.
///     Only the two kinds of map that Unicode fonts use are read: format 4, for the first 65,536 characters, and format 12, for all.
/// </remarks>
internal static class CharacterMap
{
    private const int PlatformUnicode = 0;
    private const int PlatformWindows = 3;
    private const int EncodingWindowsBasic = 1;
    private const int EncodingWindowsFull = 10;

    /// <summary>
    ///     Reads the glyph number of each character the font has, by the character's Unicode code point. Throws
    ///     <see cref="InvalidDataException" /> when it isn't a font that it can read.
    /// </summary>
    public static Dictionary<int, int> Read(ReadOnlySpan<byte> font)
    {
        try
        {
            var cmap = FindTable(font, "cmap"u8);
            // Format 12 has every character, so it's better than format 4 when a font has both
            var subtable = FindSubtable(cmap, 12) ?? FindSubtable(cmap, 4) ??
                throw new InvalidDataException("The font has no map of Unicode characters to glyphs.");
            return ReadUInt16(cmap, subtable) == 12 ? ReadFormat12(cmap[subtable..]) : ReadFormat4(cmap[subtable..]);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new InvalidDataException("The font is damaged.", exception);
        }
    }

    private static ReadOnlySpan<byte> FindTable(ReadOnlySpan<byte> font, ReadOnlySpan<byte> tag)
    {
        var version = font[..4];
        if (version.SequenceEqual("ttcf"u8))
        {
            throw new InvalidDataException("It's a font collection (.ttc), with several fonts in one file. Save each font as its own .ttf or .otf file.");
        }

        if (!version.SequenceEqual(new byte[] { 0, 1, 0, 0 }) && !version.SequenceEqual("OTTO"u8) && !version.SequenceEqual("true"u8))
        {
            throw new InvalidDataException("It isn't a TrueType or OpenType font.");
        }

        var tableCount = ReadUInt16(font, 4);
        for (var i = 0; i < tableCount; i++)
        {
            var record = 12 + (i * 16);
            if (font.Slice(record, 4).SequenceEqual(tag))
            {
                var offset = (int)ReadUInt32(font, record + 8);
                var length = (int)ReadUInt32(font, record + 12);
                return font.Slice(offset, length);
            }
        }

        throw new InvalidDataException($"The font has no {System.Text.Encoding.ASCII.GetString(tag)} table.");
    }

    // The offset of the first map in the given format that's for Unicode characters, from the start of the cmap table
    private static int? FindSubtable(ReadOnlySpan<byte> cmap, int format)
    {
        var count = ReadUInt16(cmap, 2);
        for (var i = 0; i < count; i++)
        {
            var record = 4 + (i * 8);
            var platform = ReadUInt16(cmap, record);
            var encoding = ReadUInt16(cmap, record + 2);
            var offset = (int)ReadUInt32(cmap, record + 4);
            var isUnicode = platform == PlatformUnicode ||
                            (platform == PlatformWindows && encoding is EncodingWindowsBasic or EncodingWindowsFull);
            if (isUnicode && ReadUInt16(cmap, offset) == format)
            {
                return offset;
            }
        }

        return null;
    }

    // Ranges of characters, each with its glyphs either at a fixed distance from the characters, or in a list
    private static Dictionary<int, int> ReadFormat4(ReadOnlySpan<byte> map)
    {
        var glyphs = new Dictionary<int, int>();
        var segmentCount = ReadUInt16(map, 6) / 2;
        var endsStart = 14;
        // After the ends, two bytes that are always 0
        var startsStart = endsStart + (segmentCount * 2) + 2;
        var deltasStart = startsStart + (segmentCount * 2);
        var rangeOffsetsStart = deltasStart + (segmentCount * 2);
        for (var segment = 0; segment < segmentCount; segment++)
        {
            var first = ReadUInt16(map, startsStart + (segment * 2));
            var last = ReadUInt16(map, endsStart + (segment * 2));
            var delta = ReadUInt16(map, deltasStart + (segment * 2));
            var rangeOffsetPosition = rangeOffsetsStart + (segment * 2);
            var rangeOffset = ReadUInt16(map, rangeOffsetPosition);
            // The last range is only 0xFFFF, which marks the end
            for (var character = first; character <= last && character != 0xFFFF; character++)
            {
                int glyph;
                if (rangeOffset == 0)
                {
                    glyph = (character + delta) & 0xFFFF;
                }
                else
                {
                    // The offset is from where it's stored to the glyph of the range's first character, in a list after the offsets
                    var listed = ReadUInt16(map, rangeOffsetPosition + rangeOffset + ((character - first) * 2));
                    glyph = listed == 0 ? 0 : (listed + delta) & 0xFFFF;
                }

                if (glyph != 0)
                {
                    glyphs[character] = glyph;
                }
            }
        }

        return glyphs;
    }

    // Ranges of characters, each with glyphs in a row
    private static Dictionary<int, int> ReadFormat12(ReadOnlySpan<byte> map)
    {
        var glyphs = new Dictionary<int, int>();
        var groupCount = (int)ReadUInt32(map, 12);
        for (var group = 0; group < groupCount; group++)
        {
            var record = 16 + (group * 12);
            var first = (int)ReadUInt32(map, record);
            var last = (int)ReadUInt32(map, record + 4);
            var firstGlyph = (int)ReadUInt32(map, record + 8);
            if (first < 0 || last > 0x10FFFF || last < first)
            {
                throw new InvalidDataException("The font's map of characters to glyphs is damaged.");
            }

            for (var character = first; character <= last; character++)
            {
                glyphs[character] = firstGlyph + (character - first);
            }
        }

        return glyphs;
    }

    private static int ReadUInt16(ReadOnlySpan<byte> data, int offset)
    {
        return BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset, 2));
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset)
    {
        return BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset, 4));
    }
}
