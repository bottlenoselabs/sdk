// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Text;

internal readonly record struct TextVertexUniforms(Matrix4x4 Transform);

internal readonly record struct TextFragmentUniforms(
    Vector4 Color,
    Vector4 OutlineColor,
    Vector2 AtlasSize,
    float DistanceRange,
    float OutlineWidth,
    float Softness,
    uint IsShadow);
