// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine.Models3D.Gltf;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     A vertex of Fragments.shader.cs, where it has the same fields as in the shader, but smaller whole numbers.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct FragmentVertex(
    Vector2 TexCoord,
    UShort4 Values,
    uint Column) : IGpuVertex
{
    private static readonly GpuVertexElement[] Elements =
    [
        new(0, GpuVertexElementFormat.Float2, 0),
        new(1, GpuVertexElementFormat.UShort4, 8),
        new(2, GpuVertexElementFormat.UInt, 16)
    ];

    public static ReadOnlySpan<GpuVertexElement> VertexElements => Elements;
}
