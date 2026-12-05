// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines how a <see cref="Renderer2D" /> fits its logical size into the window. See <see cref="Renderer2D.SetLogicalSize" />.
/// </summary>
[PublicAPI]
public enum LogicalPresentation
{
    /// <summary>
    ///     There's no logical size: positions are in the window's pixels.
    /// </summary>
    Disabled = 0,

    /// <summary>
    ///     Fills the window, also when that changes the shape of what's drawn.
    /// </summary>
    Stretch = 1,

    /// <summary>
    ///     As large as it fits, with the same shape. The rest of the window has the color of <see cref="Renderer2D.Clear" />.
    /// </summary>
    Letterbox = 2,

    /// <summary>
    ///     Fills the window, with the same shape. What doesn't fit is cut off.
    /// </summary>
    Overscan = 3,

    /// <summary>
    ///     As large as it fits when each pixel becomes a whole number of them, for pixel art. The rest of the window has
    ///     the color of <see cref="Renderer2D.Clear" />.
    /// </summary>
    IntegerScale = 4
}
