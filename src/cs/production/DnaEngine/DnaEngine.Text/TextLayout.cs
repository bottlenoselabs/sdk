// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text;

internal static unsafe class TextLayout
{
    public const float Size = 1024;

    public static void SetUp(TTF_Font* font)
    {
        TTF_SetFontHinting(font, TTF_HintingFlags.TTF_HINTING_NONE);
    }

    public static void SetString(TTF_Text* text, ReadOnlySpan<byte> utf8)
    {
        fixed (byte* pointer = utf8)
        {
            TTF_SetTextString(text, pointer, (ulong)utf8.Length);
        }
    }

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
