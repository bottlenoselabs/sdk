// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.SDL;

namespace Diorama;

/// <summary>
///     What the vertex shader is given for each part: the same as VertexUniforms in Model.hlsl.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct VertexUniforms(
    Matrix4x4 Transform,
    Matrix4x4 NormalTransform,
    int FirstJoint,
    int FirstMorphVertex);

/// <summary>
///     What the fragment shader is given for each part: the same as FragmentUniforms in Model.hlsl.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct FragmentUniforms(
    Rgba32F BaseColor,
    Vector4 Emissive,
    Vector3 CameraPosition,
    float AlphaCutoff,
    float NormalScale,
    float Metallic,
    float Roughness,
    float OcclusionStrength,
    float MinimumOpacity);
