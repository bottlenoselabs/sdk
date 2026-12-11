// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal readonly record struct ModelVertexUniforms(
    System.Numerics.Matrix4x4 WorldViewProjection,
    System.Numerics.Matrix4x4 World,
    System.Numerics.Matrix4x4 NormalTransform,
    uint FirstJoint,
    uint FirstMorphVertex);

internal readonly record struct ModelFragmentUniforms(
    System.Numerics.Vector4 BaseColor,
    System.Numerics.Vector4 Emissive,
    System.Numerics.Vector3 CameraPosition,
    float AlphaCutoff,
    float NormalScale,
    float Metallic,
    float Roughness,
    float OcclusionStrength,
    float MinimumOpacity);
