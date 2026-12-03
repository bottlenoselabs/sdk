// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.ImGui;

/// <summary>
///     How a window looks and behaves. The other flags that ImGui has are in <see cref="Interop.ImGuiWindowFlags" />, and can be cast.
/// </summary>
[Flags]
public enum GuiWindowFlags
{
    /// <summary>
    ///     A window with a title bar, which can be moved, resized, collapsed and docked.
    /// </summary>
    None = 0,

    /// <summary>
    ///     Without a title bar.
    /// </summary>
    NoTitleBar = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoTitleBar,

    /// <summary>
    ///     Can't be resized.
    /// </summary>
    NoResize = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoResize,

    /// <summary>
    ///     Can't be moved.
    /// </summary>
    NoMove = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoMove,

    /// <summary>
    ///     Without scroll bars. It can still be scrolled with the mouse wheel.
    /// </summary>
    NoScrollbar = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoScrollbar,

    /// <summary>
    ///     Can't be collapsed to its title bar.
    /// </summary>
    NoCollapse = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoCollapse,

    /// <summary>
    ///     Always as big as what's in it.
    /// </summary>
    AlwaysAutoResize = Interop.ImGuiWindowFlags.ImGuiWindowFlags_AlwaysAutoResize,

    /// <summary>
    ///     Without a background and border.
    /// </summary>
    NoBackground = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoBackground,

    /// <summary>
    ///     Its position and size aren't saved, or loaded.
    /// </summary>
    NoSavedSettings = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoSavedSettings
}
