// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Lava;

/// <summary>
///     What the fragment shader is given. Lava.shader.cs includes this file, so it's the same struct there.
/// </summary>
internal readonly record struct LavaUniforms(float Time, Vector2 WindowSize);
