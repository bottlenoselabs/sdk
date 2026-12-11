// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text;

internal readonly record struct FontMeasures(
    float Ascent,
    float Descent,
    float LineHeight,
    float CapHeight,
    float XHeight)
{
    public static unsafe FontMeasures Read(
        TTF_Font* font,
        float capHeight,
        float xHeight)
    {
        var ascent = TTF_GetFontAscent(font);
        var lineBoxHeight = TTF_GetFontHeight(font);
        var lineSkip = TTF_GetFontLineSkip(font);
        return new FontMeasures(
            ascent / TextLayout.Size,
            (lineBoxHeight - ascent) / TextLayout.Size,
            lineSkip / TextLayout.Size,
            capHeight,
            xHeight);
    }
}
