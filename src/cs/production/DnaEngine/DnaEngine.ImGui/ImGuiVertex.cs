// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.ImGui;

// The same as ImDrawVert, with what the GPU needs to know about it
[StructLayout(LayoutKind.Sequential)]
internal struct ImGuiVertex : IGpuVertex
{
    private static readonly GpuVertexElement[] Elements =
    [
        new(0, GpuVertexElementFormat.Float2, 0),
        new(1, GpuVertexElementFormat.Float2, 8),
        new(2, GpuVertexElementFormat.UByte4Norm, 16)
    ];

    public Vector2 Position;

    public Vector2 TexCoord;

    public uint Color;

    public static ReadOnlySpan<GpuVertexElement> VertexElements => Elements;
}
