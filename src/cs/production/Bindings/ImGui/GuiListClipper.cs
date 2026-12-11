// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;
using static bottlenoselabs.ImGui.Interop;

namespace bottlenoselabs.ImGui;

public unsafe ref struct GuiListClipper
{
    private readonly int _count;
    private ImGuiListClipper _clipper;
    private bool _hasBegun;

    public GuiListClipper(int count)
    {
        _count = count;
        _clipper = default;
    }

    public readonly int Start => _clipper.DisplayStart;

    public readonly int End => _clipper.DisplayEnd;

    public bool Step()
    {
        var clipper = (ImGuiListClipper*)Unsafe.AsPointer(ref _clipper);
        if (!_hasBegun)
        {
            _hasBegun = true;
            ImGuiListClipper_Begin(clipper, _count, -1);
        }

        return ImGuiListClipper_Step(clipper);
    }
}
