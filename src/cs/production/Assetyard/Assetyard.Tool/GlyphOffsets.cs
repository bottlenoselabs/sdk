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
        int unitsPerEm;
        try
        {
            unitsPerEm = ReadUInt16(Find(font, "head"u8), 18);
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or InvalidDataException)
        {
            return [];
        }

        var scale = FixedPoint.Divide(FontFile.LayoutSize * SubpixelsPerPixel, unitsPerEm);
        return GlyphBoxes.Read(font, scale, glyphs).ToDictionary(pair => pair.Key, pair => pair.Value.ToBitmapOffset());
    }
}
