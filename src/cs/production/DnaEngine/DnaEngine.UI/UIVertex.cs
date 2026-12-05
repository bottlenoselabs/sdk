// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;

namespace bottlenoselabs.DnaEngine.UI;

/// <summary>
///     A corner of the rectangle a box is drawn in, with what the shader needs to draw the box's shape in it. Sizes are in the panel's
///     units.
/// </summary>
/// <param name="Position">Where the corner is in the panel.</param>
/// <param name="FromCenter">Where it is from the box's center.</param>
/// <param name="HalfSize">Half the box's width and height.</param>
/// <param name="Shape">The box's corner radius, corner cut, border width and glow.</param>
/// <param name="Fill">The fill's color, linear if the target is sRGB.</param>
/// <param name="Border">The border's color.</param>
/// <param name="TexCoord">Where the corner is in the box's image, from 0 to 1 across the box.</param>
/// <param name="InnerGlow">How far the box glows in from its edge.</param>
/// <param name="InnerGlowColor">The inner glow's color.</param>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct UIVertex(
    Vector2 Position,
    Vector2 FromCenter,
    Vector2 HalfSize,
    Vector4 Shape,
    Vector4 Fill,
    Vector4 Border,
    Vector2 TexCoord,
    float InnerGlow,
    Vector4 InnerGlowColor) : IGpuVertex
{
    private static readonly GpuVertexElement[] Elements =
    [
        new(0, GpuVertexElementFormat.Float2, 0),
        new(1, GpuVertexElementFormat.Float2, 8),
        new(2, GpuVertexElementFormat.Float2, 16),
        new(3, GpuVertexElementFormat.Float4, 24),
        new(4, GpuVertexElementFormat.Float4, 40),
        new(5, GpuVertexElementFormat.Float4, 56),
        new(6, GpuVertexElementFormat.Float2, 72),
        new(7, GpuVertexElementFormat.Float, 80),
        new(8, GpuVertexElementFormat.Float4, 84)
    ];

    public static ReadOnlySpan<GpuVertexElement> VertexElements => Elements;
}
