// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Outpost;

/// <summary>
///     What the scene's vertex shader is given. Scene.shader.cs includes this file, so it's the same struct there.
/// </summary>
/// <param name="ViewProjection">The camera's view and projection, multiplied.</param>
internal readonly record struct SceneUniforms(Matrix4x4 ViewProjection);
