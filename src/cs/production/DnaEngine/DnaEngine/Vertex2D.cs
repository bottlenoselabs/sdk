// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines a corner of a triangle for <see cref="Renderer2D.RenderGeometry" />.
/// </summary>
[PublicAPI]
public record struct Vertex2D
{
    /// <summary>
    ///     The position in the render target.
    /// </summary>
    public Vector2 Position;

    /// <summary>
    ///     The color. The triangle's pixels have a mix of its corners' colors.
    /// </summary>
    public Rgba32F Color;

    /// <summary>
    ///     The position in the texture, where (0, 0) is its top left and (1, 1) its bottom right.
    /// </summary>
    public Vector2 TextureCoordinates;

    /// <summary>
    ///     Initializes a new instance of the <see cref="Vertex2D" /> struct.
    /// </summary>
    /// <param name="position">The position in the render target.</param>
    /// <param name="color">The color. The triangle's pixels have a mix of its corners' colors.</param>
    /// <param name="textureCoordinates">The position in the texture, where (0, 0) is its top left and (1, 1) its bottom right.</param>
    public Vertex2D(
        Vector2 position,
        Rgba32F color,
        Vector2 textureCoordinates = default)
    {
        Position = position;
        Color = color;
        TextureCoordinates = textureCoordinates;
    }
}
