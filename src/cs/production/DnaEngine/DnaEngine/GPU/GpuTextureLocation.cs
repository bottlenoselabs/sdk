// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A place in a texture, where a copy starts: its top left, unless set.
/// </summary>
[PublicAPI]
public record struct GpuTextureLocation
{
    /// <summary>
    ///     The texture.
    /// </summary>
    public GpuTexture Texture;

    /// <summary>
    ///     The mip map level index of the texture.
    /// </summary>
    public int MipMapLevel;

    /// <summary>
    ///     The layer of the texture, if it's an array; or the side of a cube.
    /// </summary>
    public int Layer;

    /// <summary>
    ///     The number of pixels from the left.
    /// </summary>
    public int X;

    /// <summary>
    ///     The number of pixels from the top.
    /// </summary>
    public int Y;

    /// <summary>
    ///     The slice, if it's a 3D texture.
    /// </summary>
    public int Z;
}
