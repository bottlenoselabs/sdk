// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;

namespace bottlenoselabs.GameEngine.Editor;

/// <summary>
///     What the vertex shader is given for each part. Model.shader.cs includes this file, so it's the same struct there.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ModelVertexUniforms(
    Matrix4x4 Transform,
    Matrix4x4 NormalTransform,
    uint FirstJoint,
    uint FirstMorphVertex);

/// <summary>
///     What the fragment shader is given for each part: its material, and where the camera is.
/// </summary>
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
