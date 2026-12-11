// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using static bottlenoselabs.Assetyard.FontTables;

namespace bottlenoselabs.Assetyard;

internal readonly record struct LetterHeights(
    float CapHeight,
    float XHeight)
{
    private const int Capital = 'H';
    private const int Lowercase = 'x';
    private const int FirstVersionWithHeights = 2;
    private const int XHeightOffset = 86;
    private const int CapHeightOffset = 88;

    public static LetterHeights Read(ReadOnlySpan<byte> font, IReadOnlyDictionary<int, int> glyphsOfCharacters)
    {
        int unitsPerEm;
        long capHeight;
        long xHeight;
        try
        {
            unitsPerEm = ReadUInt16(Find(font, "head"u8), 18);
            (capHeight, xHeight) = ReadFromTable(font);
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or InvalidDataException)
        {
            return default;
        }

        if (unitsPerEm == 0)
        {
            return default;
        }

        if (capHeight <= 0)
        {
            capHeight = MeasureTop(font, glyphsOfCharacters, Capital);
        }

        if (xHeight <= 0)
        {
            xHeight = MeasureTop(font, glyphsOfCharacters, Lowercase);
        }

        return new LetterHeights((float)capHeight / unitsPerEm, (float)xHeight / unitsPerEm);
    }

    private static (long CapHeight, long XHeight) ReadFromTable(ReadOnlySpan<byte> font)
    {
        var hasHeights = TryFind(font, "OS/2"u8, out var table) &&
            table.Length >= CapHeightOffset + sizeof(short) &&
            ReadUInt16(table, 0) >= FirstVersionWithHeights;
        return hasHeights ? (ReadInt16(table, CapHeightOffset), ReadInt16(table, XHeightOffset)) : (0, 0);
    }

    private static long MeasureTop(
        ReadOnlySpan<byte> font,
        IReadOnlyDictionary<int, int> glyphsOfCharacters,
        int character)
    {
        if (!glyphsOfCharacters.TryGetValue(character, out var glyph))
        {
            return 0;
        }

        var boxes = GlyphBoxes.Read(font, FixedPoint.One, [glyph]);
        return boxes.TryGetValue(glyph, out var box) && !box.IsEmpty ? Math.Max(0, box.Top) : 0;
    }
}
