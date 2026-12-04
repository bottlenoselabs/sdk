// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;
using bottlenoselabs.SDL;

namespace bottlenoselabs.GameEngine.Editor;

// The same as VertexUniforms in Model.hlsl
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ModelVertexUniforms(
    Matrix4x4 Transform,
    Matrix4x4 NormalTransform,
    int FirstJoint,
    int FirstMorphVertex);

// The same as FragmentUniforms in Model.hlsl
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ModelFragmentUniforms(
    Rgba32F BaseColor,
    Vector4 Emissive,
    Vector3 CameraPosition,
    float AlphaCutoff,
    float NormalScale,
    float Metallic,
    float Roughness,
    float OcclusionStrength,
    float MinimumOpacity);
