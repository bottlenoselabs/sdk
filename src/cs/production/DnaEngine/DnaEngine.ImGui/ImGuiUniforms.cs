// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.ImGui;

/// <summary>
///     What the vertex shader is given: how to get from ImGui's coordinates to the GPU's. ImGui.shader.cs includes this file, so it's the same
///     struct there.
/// </summary>
internal readonly record struct ImGuiVertexUniforms(Vector2 Scale, Vector2 Translation);

/// <summary>
///     What the fragment shader is given for each texture: 1 for one with an sRGB format, which the GPU makes linear when it's read, and 0 for
///     others.
/// </summary>
internal readonly record struct ImGuiFragmentUniforms(uint IsLinear);
