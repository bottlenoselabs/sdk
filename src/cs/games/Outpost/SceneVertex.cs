// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Outpost;

/// <summary>
///     A corner of a face of one of the scene's blocks, in the world.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct SceneVertex(
    Vector3 Position,
    Vector3 Normal,
    Vector4 Color) : IGpuVertex
{
    private static readonly GpuVertexElement[] Elements =
    [
        new(0, GpuVertexElementFormat.Float3, 0),
        new(1, GpuVertexElementFormat.Float3, 12),
        new(2, GpuVertexElementFormat.Float4, 24)
    ];

    public static ReadOnlySpan<GpuVertexElement> VertexElements => Elements;
}
