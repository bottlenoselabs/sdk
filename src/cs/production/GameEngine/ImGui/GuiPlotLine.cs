// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.ImGui;

/// <summary>
///     One of several lines that <see cref="Gui" /> shows over each other.
/// </summary>
/// <param name="Values">The numbers, from left to right.</param>
/// <param name="Color">The line's color: red, green, blue and alpha, from 0 to 1.</param>
/// <param name="IsBars">Whether to show a bar for each number instead of a line, such as for when something happened.</param>
public readonly record struct GuiPlotLine(
    ReadOnlyMemory<float> Values,
    Vector4 Color,
    bool IsBars = false);
