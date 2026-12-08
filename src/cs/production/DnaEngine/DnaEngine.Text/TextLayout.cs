// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text;

/// <summary>
///     Lays texts out with SDL_ttf, and places the glyphs of a font's atlas where it puts them.
/// </summary>
internal static unsafe class TextLayout
{
    /// <summary>
    ///     How many pixels an em is where SDL_ttf lays texts out. It places glyphs on whole pixels, so at this size they're at most a
    ///     1024th of an em from where they would be.
    /// </summary>
    public const float Size = 1024;

    /// <summary>
    ///     Sets up a font, opened at <see cref="Size" />, to lay texts out with.
    /// </summary>
    public static void SetUp(TTF_Font* font)
    {
        // Without hinting, which moves outlines to whole pixels of small text: the atlas has the outlines as they are
        TTF_SetFontHinting(font, TTF_HintingFlags.TTF_HINTING_NONE);
    }

    /// <summary>
    ///     Changes what a text says, which SDL_ttf copies.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="utf8">What it says, in UTF-8, without a zero at the end.</param>
    public static void SetString(TTF_Text* text, ReadOnlySpan<byte> utf8)
    {
        // An empty span's pointer is null, which empties the text. A pointer with a length of 0 would be a string up to a zero byte: SDL_ttf
        // would read past the span, to whatever is there
        fixed (byte* pointer = utf8)
        {
            TTF_SetTextString(text, pointer, (ulong)utf8.Length);
        }
    }

    /// <summary>
    ///     Lays a text out, and adds six vertices for each of its glyphs that has something to draw, in ems from its top left corner.
    /// </summary>
    /// <returns>The text's width and height, in ems.</returns>
    public static Vector2 LayOut(
        TTF_Text* text,
        IReadOnlyDictionary<int, GpuFontGlyph> glyphs,
        List<TextVertex> vertices,
        List<int> missingGlyphs)
    {
        TTF_UpdateText(text);
        var data = (TextData.TTF_TextData*)text->@internal;
        for (var i = 0; i < data->num_ops; i++)
        {
            var operation = &data->ops[i];
            if (operation->cmd != TextData.DrawCommandCopy)
            {
                continue;
            }

            var index = (int)operation->glyph_index;
            if (!glyphs.TryGetValue(index, out var glyph))
            {
                missingGlyphs.Add(index);
                continue;
            }

            if (!glyph.IsEmpty)
            {
                AddGlyph(vertices, glyph, operation);
            }
        }

        return new Vector2(data->w, data->h) / Size;
    }

    private static void AddGlyph(
        List<TextVertex> vertices,
        GpuFontGlyph glyph,
        TextData.TTF_DrawOperation* operation)
    {
        // SDL_ttf cuts off the parts of bitmaps that are outside the text: src is the part it kept, so dst - src is where the whole
        // bitmap is. From that, where the glyph is on the baseline
        var source = new Vector2(operation->src.x, operation->src.y);
        var destination = new Vector2(operation->dst.x, operation->dst.y);
        var bitmapPosition = destination - source;
        var penPosition = (bitmapPosition - glyph.PenToBitmap) / Size;

        var topLeft = new TextVertex(penPosition + glyph.PlaneMin, glyph.TexCoordMin);
        var bottomRight = new TextVertex(penPosition + glyph.PlaneMax, glyph.TexCoordMax);
        var topRight = new TextVertex(
            new Vector2(bottomRight.Position.X, topLeft.Position.Y),
            new Vector2(glyph.TexCoordMax.X, glyph.TexCoordMin.Y));
        var bottomLeft = new TextVertex(
            new Vector2(topLeft.Position.X, bottomRight.Position.Y),
            new Vector2(glyph.TexCoordMin.X, glyph.TexCoordMax.Y));
        vertices.Add(topLeft);
        vertices.Add(topRight);
        vertices.Add(bottomLeft);
        vertices.Add(topRight);
        vertices.Add(bottomRight);
        vertices.Add(bottomLeft);
    }
}
