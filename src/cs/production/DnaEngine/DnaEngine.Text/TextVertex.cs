// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;

namespace bottlenoselabs.DnaEngine.Text;

/// <summary>
///     A corner of a glyph: where it is in the text, in ems, and where it is in the atlas.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct TextVertex(
    Vector2 Position,
    Vector2 TexCoord) : IGpuVertex
{
    private static readonly GpuVertexElement[] Elements =
    [
        new(0, GpuVertexElementFormat.Float2, 0),
        new(1, GpuVertexElementFormat.Float2, 8)
    ];

    public static ReadOnlySpan<GpuVertexElement> VertexElements => Elements;
}
