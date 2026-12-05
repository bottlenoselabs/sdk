// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Paddles;

/// <summary>
///     Draws numbers as seven-segment digits, with rectangles only, so the game needs no font.
/// </summary>
internal static class Digits
{
    public const float DigitWidth = 36;
    public const float DigitHeight = 64;
    private const float Thickness = 8;
    private const float Spacing = 12;

    // Segments, one bit each: top, top right, bottom right, bottom, bottom left, top left, middle
    private static readonly byte[] SegmentsOfDigit =
    [
        0b0111111, // 0
        0b0000110, // 1
        0b1011011, // 2
        0b1001111, // 3
        0b1100110, // 4
        0b1101101, // 5
        0b1111101, // 6
        0b0000111, // 7
        0b1111111, // 8
        0b1101111, // 9
    ];

    public static float MeasureWidth(int number)
    {
        var digitCount = number.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
        return (digitCount * DigitWidth) + ((digitCount - 1) * Spacing);
    }

    public static void Draw(
        Renderer2D renderer,
        int number,
        float x,
        float y)
    {
        foreach (var character in number.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            DrawDigit(renderer, character - '0', x, y);
            x += DigitWidth + Spacing;
        }
    }

    private static void DrawDigit(
        Renderer2D renderer,
        int digit,
        float x,
        float y)
    {
        var segments = SegmentsOfDigit[digit];
        const float halfHeight = DigitHeight / 2;
        Span<RectangleF> rectangles =
        [
            new() { X = x, Y = y, Width = DigitWidth, Height = Thickness }, // Top
            new() { X = x + DigitWidth - Thickness, Y = y, Width = Thickness, Height = halfHeight }, // Top right
            new() { X = x + DigitWidth - Thickness, Y = y + halfHeight, Width = Thickness, Height = halfHeight }, // Bottom right
            new() { X = x, Y = y + DigitHeight - Thickness, Width = DigitWidth, Height = Thickness }, // Bottom
            new() { X = x, Y = y + halfHeight, Width = Thickness, Height = halfHeight }, // Bottom left
            new() { X = x, Y = y, Width = Thickness, Height = halfHeight }, // Top left
            new() { X = x, Y = y + halfHeight - (Thickness / 2), Width = DigitWidth, Height = Thickness }, // Middle
        ];

        for (var i = 0; i < rectangles.Length; i++)
        {
            if ((segments & (1 << i)) != 0)
            {
                renderer.RenderRectangleFill(rectangles[i]);
            }
        }
    }
}
