// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using static bottlenoselabs.Assetyard.FontTables;

namespace bottlenoselabs.Assetyard;

internal static class GlyphBoxes
{
    public static Dictionary<int, ControlBox> Read(
        ReadOnlySpan<byte> font,
        long scale,
        IEnumerable<int> glyphs)
    {
        var boxes = new Dictionary<int, ControlBox>();
        try
        {
            if (TryFind(font, "glyf"u8, out _))
            {
                var outlines = new TrueTypeOutlines(font, scale);
                foreach (var glyph in glyphs)
                {
                    if (outlines.TryMeasure(glyph, out var box))
                    {
                        boxes[glyph] = box;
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
                        boxes[glyph] = box;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or IndexOutOfRangeException or InvalidDataException or NotSupportedException)
        {
            return boxes;
        }

        return boxes;
    }
}
