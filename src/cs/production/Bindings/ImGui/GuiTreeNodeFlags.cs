// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.ImGui;

[Flags]
public enum GuiTreeNodeFlags
{
    None = 0,

    Selected = Interop.ImGuiTreeNodeFlags.ImGuiTreeNodeFlags_Selected,

    NoTreePushOnOpen = Interop.ImGuiTreeNodeFlags.ImGuiTreeNodeFlags_NoTreePushOnOpen,

    DefaultOpen = Interop.ImGuiTreeNodeFlags.ImGuiTreeNodeFlags_DefaultOpen,

    OpenOnDoubleClick = Interop.ImGuiTreeNodeFlags.ImGuiTreeNodeFlags_OpenOnDoubleClick,

    OpenOnArrow = Interop.ImGuiTreeNodeFlags.ImGuiTreeNodeFlags_OpenOnArrow,

    Leaf = Interop.ImGuiTreeNodeFlags.ImGuiTreeNodeFlags_Leaf,

    SpanAvailableWidth = Interop.ImGuiTreeNodeFlags.ImGuiTreeNodeFlags_SpanAvailWidth
}
