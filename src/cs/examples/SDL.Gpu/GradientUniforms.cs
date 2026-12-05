// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Examples.SDL.Gpu;

/// <summary>
///     What <c>ComputeUniforms.shader.cs</c> is given for each frame. The example and the shader both have this file.
/// </summary>
internal readonly record struct GradientUniforms(Vector2 TextureSize, float Time);
