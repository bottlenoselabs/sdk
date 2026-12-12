// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.DnaEngine;

namespace Metropolis;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct BoxVertex(
    Vector3 Position,
    Vector3 Normal) : IGpuVertex
{
    private static readonly GpuVertexElement[] Elements =
    [
        new(0, GpuVertexElementFormat.Float3, 0),
        new(1, GpuVertexElementFormat.Float3, 12)
    ];

    public static ReadOnlySpan<GpuVertexElement> VertexElements => Elements;
}
