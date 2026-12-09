// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;

namespace bottlenoselabs.DnaEngine.UI;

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
