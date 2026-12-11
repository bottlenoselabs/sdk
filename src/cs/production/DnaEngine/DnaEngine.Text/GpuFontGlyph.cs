// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text;

internal readonly record struct GpuFontGlyph(
    Vector2 PenToBitmap,
    Vector2 PlaneMin,
    Vector2 PlaneMax,
    Vector2 TexCoordMin,
    Vector2 TexCoordMax,
    bool IsEmpty)
{
    public static unsafe bool TryCreate(
        TTF_Font* font,
        FontFile.Glyph glyph,
        Vector2 atlasSize,
        out GpuFontGlyph atlasGlyph)
    {
        var (left, top) = glyph.BitmapOffset;
        if (glyph.Character != FontFile.NoCharacter && !TTF_GetGlyphMetrics(font, (uint)glyph.Character, &left, null, null, &top, null))
        {
            atlasGlyph = default;
            return false;
        }

        var plane = glyph.PlaneBounds;
        var atlas = glyph.AtlasBounds;
        atlasGlyph = new GpuFontGlyph(
            new Vector2(left, -top),
            new Vector2(plane.Left, plane.Top),
            new Vector2(plane.Right, plane.Bottom),
            new Vector2(atlas.Left, atlas.Top) / atlasSize,
            new Vector2(atlas.Right, atlas.Bottom) / atlasSize,
            atlas.IsEmpty);
        return true;
    }
}
