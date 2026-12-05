// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.UI;

/// <summary>
///     How a box of a <see cref="GameUI" /> looks, such as a panel, a button or a bar: its color, its border and its corners. Sizes are in the
///     panel's units.
/// </summary>
/// <param name="Fill">The color inside the box. For an image, the color its pixels are multiplied by: white keeps them as they are.</param>
[PublicAPI]
public readonly record struct UIBoxStyle(Rgba32F Fill)
{
    /// <summary>
    ///     Gets the color of the border. It's drawn inside the box, over the fill.
    /// </summary>
    public Rgba32F BorderColor { get; init; }

    /// <summary>
    ///     Gets how wide the border is. 0, the default, has none.
    /// </summary>
    public float BorderWidth { get; init; }

    /// <summary>
    ///     Gets the radius of the corners. 0, the default, keeps them square.
    /// </summary>
    public float CornerRadius { get; init; }

    /// <summary>
    ///     Gets how much of each corner is cut off, at 45 degrees, measured along an edge: the look of science fiction. 0, the default, cuts
    ///     nothing.
    /// </summary>
    public float CornerCut { get; init; }

    /// <summary>
    ///     Gets how far the box glows out of its edge, in the border's color, or the fill's without a border. 0, the default, doesn't glow.
    /// </summary>
    public float Glow { get; init; }

    /// <summary>
    ///     Gets how far the box glows in from its edge, in <see cref="InnerGlowColor" />, over the fill: for example, a box over the whole
    ///     screen, with a transparent fill and a red inner glow, is a vignette that shows the player is hurt. 0, the default, doesn't
    ///     glow.
    /// </summary>
    public float InnerGlow { get; init; }

    /// <summary>
    ///     Gets the color of the inner glow.
    /// </summary>
    public Rgba32F InnerGlowColor { get; init; }
}
