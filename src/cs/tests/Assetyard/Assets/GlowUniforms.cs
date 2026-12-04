// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

public record struct GlowUniforms(
    Vector3 Color,
    float Time,
    Vector2 Center);
