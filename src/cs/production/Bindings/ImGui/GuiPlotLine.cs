// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.ImGui;

public readonly record struct GuiPlotLine(
    ReadOnlyMemory<float> Values,
    Vector4 Color,
    bool IsBars = false);
