// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Outpost;

internal readonly record struct BlockUniforms(
    Matrix4x4 WorldViewProjection,
    Matrix4x4 World,
    Vector4 Color);
