// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal readonly record struct GltfRigChannel(
    int Node,
    GltfProperty Property,
    GltfInterpolation Interpolation,
    int FirstTime,
    int TimeCount,
    int FirstValue,
    int MorphWeight)
{
    public int ValueCount => Interpolation == GltfInterpolation.CubicSpline ? TimeCount * 3 : TimeCount;
}
