// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.ImGui;

/// <summary>
///     When to set a window's position or size.
/// </summary>
public enum GuiCondition
{
    /// <summary>
    ///     Only if nothing is saved for the window. What the user does with it stays after that.
    /// </summary>
    FirstUse = 0,

    /// <summary>
    ///     Only the first time since the application started.
    /// </summary>
    Once,

    /// <summary>
    ///     Each time the window appears after it was hidden.
    /// </summary>
    Appearing,

    /// <summary>
    ///     Each frame, so the user can't change it.
    /// </summary>
    Always
}
