// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
[StructLayout(LayoutKind.Sequential)]
public record struct GpuModelVertex : IGpuVertex
{
    private static readonly GpuVertexElement[] Elements =
    [
        new(0, GpuVertexElementFormat.Float3, 0),
        new(1, GpuVertexElementFormat.Float3, 12),
        new(2, GpuVertexElementFormat.Float2, 24),
        new(3, GpuVertexElementFormat.Float4, 32),
        new(4, GpuVertexElementFormat.UShort4, 48),
        new(5, GpuVertexElementFormat.UShort4Norm, 56),
        new(6, GpuVertexElementFormat.UInt, 64)
    ];

    public Vector3 Position;

    public Vector3 Normal;

    public Vector2 TexCoord;

    public Vector4 Color;

    public UShort4 Joints;

    public UShort4 Weights;

    public uint MorphVertex;

    public static ReadOnlySpan<GpuVertexElement> VertexElements => Elements;
}
