// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;

namespace bottlenoselabs.DnaEngine.Editor;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ModelVertexUniforms(
    Matrix4x4 Transform,
    Matrix4x4 NormalTransform,
    uint FirstJoint,
    uint FirstMorphVertex);

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ModelFragmentUniforms(
    Vector4 BaseColor,
    Vector4 Emissive,
    Vector3 CameraPosition,
    float AlphaCutoff,
    float NormalScale,
    float Metallic,
    float Roughness,
    float OcclusionStrength,
    float MinimumOpacity);
