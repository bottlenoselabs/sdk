// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Paddles;

/// <summary>
///     The size of the court, which is also the window's size, and how it's drawn.
/// </summary>
internal static class Court
{
    public const int Width = 960;
    public const int Height = 600;
    public const float WallThickness = 12;

    public static readonly Rgba8U Background = 0x14182BFF;
    public static readonly Rgba8U Lines = 0x3A4466FF;

    public static void Draw(Renderer2D renderer)
    {
        renderer.DrawColor = Background;
        renderer.Clear();

        renderer.DrawColor = Lines;
        renderer.RenderRectangleFill(new RectangleF { X = 0, Y = 0, Width = Width, Height = WallThickness });
        renderer.RenderRectangleFill(new RectangleF { X = 0, Y = Height - WallThickness, Width = Width, Height = WallThickness });

        // Dashed line down the middle
        const float dashWidth = 4;
        const float dashHeight = 18;
        const float dashGap = 14;
        for (var y = WallThickness + dashGap; y < Height - WallThickness - dashHeight; y += dashHeight + dashGap)
        {
            renderer.RenderRectangleFill(new RectangleF { X = (Width - dashWidth) / 2, Y = y, Width = dashWidth, Height = dashHeight });
        }
    }
}
