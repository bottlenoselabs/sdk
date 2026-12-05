// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text;

/// <summary>
///     A glyph in a font's atlas, and where SDL_ttf places it.
/// </summary>
/// <param name="PenToBitmap">
///     From where the glyph is on the baseline, to the top left corner of the bitmap that SDL_ttf would draw for it, in its pixels at
///     <see cref="TextLayout.Size" />, with y down.
/// </param>
/// <param name="PlaneMin">The top left corner of the rectangle to draw it in, in ems from where it is on the baseline, with y down.</param>
/// <param name="PlaneMax">The bottom right corner of that rectangle.</param>
/// <param name="TexCoordMin">The top left corner of the glyph in the atlas, from 0 to 1.</param>
/// <param name="TexCoordMax">The bottom right corner of the glyph in the atlas.</param>
/// <param name="IsEmpty">Whether it has nothing to draw, such as a space.</param>
internal readonly record struct GpuFontGlyph(
    Vector2 PenToBitmap,
    Vector2 PlaneMin,
    Vector2 PlaneMax,
    Vector2 TexCoordMin,
    Vector2 TexCoordMax,
    bool IsEmpty)
{
    /// <summary>
    ///     Gets a glyph of a cooked font, with where SDL_ttf places it in the font at <see cref="TextLayout.Size" />.
    /// </summary>
    public static unsafe bool TryCreate(
        TTF_Font* font,
        FontFile.Glyph glyph,
        Vector2 atlasSize,
        out GpuFontGlyph atlasGlyph)
    {
        // Where SDL_ttf places the glyph's bitmap, from where the glyph is on the baseline. It only gives that by character
        int left;
        int top;
        if (!TTF_GetGlyphMetrics(font, (uint)glyph.Character, &left, null, null, &top, null))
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
