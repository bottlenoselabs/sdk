// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.ImGui;

[Flags]
public enum GuiWindowFlags
{
    None = 0,

    NoTitleBar = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoTitleBar,

    NoResize = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoResize,

    NoMove = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoMove,

    NoScrollbar = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoScrollbar,

    NoCollapse = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoCollapse,

    AlwaysAutoResize = Interop.ImGuiWindowFlags.ImGuiWindowFlags_AlwaysAutoResize,

    NoBackground = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoBackground,

    NoSavedSettings = Interop.ImGuiWindowFlags.ImGuiWindowFlags_NoSavedSettings
}
