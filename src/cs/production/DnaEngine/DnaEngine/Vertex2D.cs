// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct Vertex2D
{
    public Vector2 Position;

    public Rgba32F Color;

    public Vector2 TextureCoordinates;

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
