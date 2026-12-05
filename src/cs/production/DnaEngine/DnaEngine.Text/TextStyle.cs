// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.Text;

/// <summary>
///     How <see cref="TextRenderer" /> draws a text: its color, an outline around its glyphs, and a shadow under them. Widths and offsets
///     are in ems, so the same style fits a text of any size.
/// </summary>
/// <remarks>
///     The outline and the shadow's edge reach at most a sixth of an em out of the glyphs, as far as the cooked font has distances: a
///     wider one is drawn that wide.
/// </remarks>
/// <param name="Color">The color of the glyphs.</param>
[PublicAPI]
public readonly record struct TextStyle(Rgba32F Color)
{
    /// <summary>
    ///     Gets the color of the outline. Transparent, the default, has none.
    /// </summary>
    public Rgba32F OutlineColor { get; init; }

    /// <summary>
    ///     Gets how far the outline reaches out of the glyphs, in ems, such as 0.05.
    /// </summary>
    public float OutlineWidth { get; init; }

    /// <summary>
    ///     Gets the color of the shadow. Transparent, the default, has none.
    /// </summary>
    public Rgba32F ShadowColor { get; init; }

    /// <summary>
    ///     Gets how far the shadow is from the glyphs, in ems, with y down as in the text, such as (0.05, 0.05).
    /// </summary>
    public Vector2 ShadowOffset { get; init; }

    /// <summary>
    ///     Gets how wide the shadow's edge is, in ems: 0, the default, is a sharp edge.
    /// </summary>
    public float ShadowSoftness { get; init; }
}
