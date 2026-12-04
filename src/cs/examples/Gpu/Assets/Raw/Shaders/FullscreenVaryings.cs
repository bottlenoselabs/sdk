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
}
