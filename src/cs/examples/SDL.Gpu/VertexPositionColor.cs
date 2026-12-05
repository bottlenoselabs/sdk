// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu;

/// <summary>
///     A vertex with a color. Shaders get the color's bytes as numbers from 0 to 1.
/// </summary>
[GpuVertex]
internal partial struct VertexPositionColor(Vector3 position, Rgba8U color)
{
    public Vector3 Position = position;
    public Rgba8U Color = color;
}
