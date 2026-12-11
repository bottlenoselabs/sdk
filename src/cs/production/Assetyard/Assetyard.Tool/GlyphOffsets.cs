// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine.Text;
using static bottlenoselabs.Assetyard.FontTables;

namespace bottlenoselabs.Assetyard;

internal static class GlyphOffsets
{
    private const int SubpixelsPerPixel = 64;

    public static Dictionary<int, FontFile.BitmapOffset> Read(ReadOnlySpan<byte> font, IEnumerable<int> glyphs)
    {
        var offsets = new Dictionary<int, FontFile.BitmapOffset>();
        try
        {
            var unitsPerEm = ReadUInt16(Find(font, "head"u8), 18);
            var scale = FixedPoint.Divide(FontFile.LayoutSize * SubpixelsPerPixel, unitsPerEm);
            if (TryFind(font, "glyf"u8, out _))
            {
                var outlines = new TrueTypeOutlines(font, scale);
                foreach (var glyph in glyphs)
                {
                    if (outlines.TryMeasure(glyph, out var box))
                    {
                        offsets[glyph] = box.ToBitmapOffset();
                    }
                }
            }
            else
            {
                var outlines = new CffOutlines(font, scale);
                foreach (var glyph in glyphs)
                {
                    if (outlines.TryMeasure(glyph, out var box))
                    {
                        offsets[glyph] = box.ToBitmapOffset();
                    }
                }
            }
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or IndexOutOfRangeException or InvalidDataException or NotSupportedException)
        {
            return offsets;
        }

        return offsets;
    }
}
