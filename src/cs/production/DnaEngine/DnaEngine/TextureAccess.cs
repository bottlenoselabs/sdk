// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines how the pixels of a <see cref="Texture" /> change.
/// </summary>
[PublicAPI]
public enum TextureAccess
{
    /// <summary>
    ///     Rarely: with <see cref="Texture.Update(ReadOnlySpan{byte}, int, Rectangle?)" />.
    /// </summary>
    Static = 0,

    /// <summary>
    ///     Often, such as in each frame: with <see cref="Texture.Lock" />.
    /// </summary>
    Streaming = 1,

    /// <summary>
    ///     By drawing into it: with <see cref="Renderer2D.RenderTarget" />.
    /// </summary>
    Target = 2
}
