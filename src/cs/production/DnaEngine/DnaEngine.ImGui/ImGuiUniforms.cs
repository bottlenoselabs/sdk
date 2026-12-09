// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.ImGui;

internal readonly record struct ImGuiVertexUniforms(Vector2 Scale, Vector2 Translation);

internal readonly record struct ImGuiFragmentUniforms(uint IsLinear);
