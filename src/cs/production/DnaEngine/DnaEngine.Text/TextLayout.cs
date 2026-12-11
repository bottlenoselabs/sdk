// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text;

internal static unsafe class TextLayout
{
    public const float Size = FontFile.LayoutSize;

    private const int MissingGlyphIndex = 0;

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
        List<MissingGlyph> missingGlyphs,
        List<float> baselines)
    {
        TTF_UpdateText(text);
        var data = (TextData.TTF_TextData*)text->@internal;
        FindBaselines(TTF_GetTextFont(text), data, baselines);
        for (var i = 0; i < data->num_ops; i++)
        {
            var operation = &data->ops[i];
            if (operation->cmd != TextData.DrawCommandCopy)
            {
                continue;
            }

            var index = (int)operation->glyph_index;
            if (glyphs.TryGetValue(index, out var glyph))
            {
                if (!glyph.IsEmpty)
                {
                    AddGlyph(vertices, glyph, GetBitmapPosition(operation) - glyph.PenToBitmap);
                }

                continue;
            }

            var character = GetCharacter(text, GetOffsetInText(text, data, operation));
            missingGlyphs.Add(new MissingGlyph(index, character));
            if (glyphs.TryGetValue(MissingGlyphIndex, out var box) && !box.IsEmpty)
            {
                AddBoxInPlaceOf(vertices, box, operation, character);
            }
        }

        return new Vector2(data->w, data->h) / Size;
    }

    private static void FindBaselines(
        TTF_Font* font,
        TextData.TTF_TextData* data,
        List<float> baselines)
    {
        baselines.Clear();
        var ascent = TTF_GetFontAscent(font);
        var lineSkip = TTF_GetFontLineSkip(font);
        for (var i = 0; i < data->num_clusters; i++)
        {
            var cluster = &data->clusters[i];
            var line = cluster->line_index;
            while (baselines.Count <= line)
            {
                var lineTop = baselines.Count * lineSkip;
                baselines.Add((lineTop + ascent) / Size);
            }

            if (line >= 0 && cluster->rect.h > 0)
            {
                baselines[line] = (cluster->rect.y + ascent) / Size;
            }
        }

        if (baselines.Count == 0)
        {
            baselines.Add(ascent / Size);
        }
    }

    private static Vector2 GetBitmapPosition(TextData.TTF_DrawOperation* operation)
    {
        var source = new Vector2(operation->src.x, operation->src.y);
        var destination = new Vector2(operation->dst.x, operation->dst.y);
        return destination - source;
    }

    private static int GetOffsetInText(
        TTF_Text* text,
        TextData.TTF_TextData* data,
        TextData.TTF_DrawOperation* operation)
    {
        var bitmapTop = operation->dst.y - operation->src.y;
        var lineSkip = TTF_GetFontLineSkip(TTF_GetTextFont(text));
        var line = -1;
        var offset = -1;
        for (var i = 0; i < data->num_clusters; i++)
        {
            var cluster = &data->clusters[i];
            var lineTopBeforeMovingDown = cluster->line_index * lineSkip;
            var isLowerLine = cluster->line_index > line && lineTopBeforeMovingDown <= bitmapTop;
            if (isLowerLine && cluster->offset == GetLineStart(text, cluster->line_index) + operation->text_offset)
            {
                line = cluster->line_index;
                offset = cluster->offset;
            }
        }

        return offset;
    }

    private static int GetLineStart(TTF_Text* text, int line)
    {
        TTF_SubString substring;
        return TTF_GetTextSubStringForLine(text, line, &substring) ? substring.offset : -1;
    }

    private static Rune GetCharacter(TTF_Text* text, int offset)
    {
        var utf8 = MemoryMarshal.CreateReadOnlySpanFromNullTerminated((byte*)text->text.Pointer);
        var isInText = offset >= 0 && offset < utf8.Length;
        return isInText && Rune.DecodeFromUtf8(utf8[offset..], out var character, out _) == OperationStatus.Done
            ? character
            : Rune.ReplacementChar;
    }

    private static void AddBoxInPlaceOf(
        List<TextVertex> vertices,
        GpuFontGlyph box,
        TextData.TTF_DrawOperation* operation,
        Rune character)
    {
        int left;
        int top;
        int advance;
        if (!TTF_GetGlyphMetrics(operation->glyph_font, (uint)character.Value, &left, null, null, &top, &advance))
        {
            return;
        }

        var penToBitmap = new Vector2(left, -top);
        var penPosition = GetBitmapPosition(operation) - penToBitmap;
        var middleOfAdvance = advance / 2f;
        var middleOfBox = (box.PlaneMin.X + box.PlaneMax.X) / 2 * Size;
        var boxPenPosition = penPosition + new Vector2(middleOfAdvance - middleOfBox, 0);
        AddGlyph(vertices, box, boxPenPosition);
    }

    private static void AddGlyph(
        List<TextVertex> vertices,
        GpuFontGlyph glyph,
        Vector2 penPositionInPixels)
    {
        var penPosition = penPositionInPixels / Size;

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
