// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Metropolis;

internal readonly record struct BoxUniforms(
    Matrix4x4 ViewProjection,
    Vector4 TowardLight,
    Vector4 LightColor,
    Vector4 SkyColor,
    Vector4 GroundColor);
