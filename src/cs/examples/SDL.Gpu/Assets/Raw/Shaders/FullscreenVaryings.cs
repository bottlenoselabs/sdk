// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     From the vertex shader to the fragment shader, for those that draw over a whole texture.
/// </summary>
internal struct FullscreenVaryings
{
    public Vector2 TexCoord;

    [Position]
    public Vector4 Position;

    /// <summary>
    ///     Gets a corner of one triangle that covers the whole texture: two of its corners are outside of it.
    /// </summary>
    public static FullscreenVaryings GetCorner(uint id)
    {
        var texCoord = Vector2.Zero;
        if (id == 1)
        {
            texCoord.X = 2;
        }
        else if (id == 2)
        {
            texCoord.Y = 2;
        }

        var topLeft = new Vector2(-1, 1);
        var bottomRight = new Vector2(1, -1);
        var position = topLeft + (texCoord * (bottomRight - topLeft));

        FullscreenVaryings output;
        output.TexCoord = texCoord;
        output.Position = new Vector4(position, 0, 1);
        return output;
    }
}
