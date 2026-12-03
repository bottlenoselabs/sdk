// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL.Models3D.Gltf;

/// <summary>
///     A vertex of a <see cref="GpuModel" />. In HLSL: <c>float3 Position : TEXCOORD0</c>, <c>float3 Normal : TEXCOORD1</c>,
///     <c>float2 TexCoord : TEXCOORD2</c> and <c>float4 Color : TEXCOORD3</c>.
/// </summary>
[PublicAPI]
[StructLayout(LayoutKind.Sequential)]
public record struct GpuModelVertex : IGpuVertex
{
    private static readonly GpuVertexElement[] Elements =
    [
        new(0, GpuVertexElementFormat.Float3, 0),
        new(1, GpuVertexElementFormat.Float3, 12),
        new(2, GpuVertexElementFormat.Float2, 24),
        new(3, GpuVertexElementFormat.Float4, 32)
    ];

    /// <summary>
    ///     The position, before the part's <see cref="GpuModelPart.Transform" />.
    /// </summary>
    public Vector3 Position;

    /// <summary>
    ///     The direction the surface faces, with a length of 1, before the part's <see cref="GpuModelPart.Transform" />.
    /// </summary>
    public Vector3 Normal;

    /// <summary>
    ///     The position in a texture, from (0, 0) at the top left to (1, 1). (0, 0) when the model has no UV map.
    /// </summary>
    public Vector2 TexCoord;

    /// <summary>
    ///     The vertex color, to multiply with the material's. White when the model has none.
    /// </summary>
    public Vector4 Color;

    /// <inheritdoc />
    public static ReadOnlySpan<GpuVertexElement> VertexElements => Elements;
}
