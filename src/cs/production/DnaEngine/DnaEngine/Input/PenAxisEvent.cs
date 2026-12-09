// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct PenAxisEvent
{
    public readonly Window Window;

    public readonly int PenId;

    public readonly PenAxis Axis;

    public readonly float Value;

    internal PenAxisEvent(
        Window window,
        int penId,
        PenAxis axis,
        float value)
    {
        Window = window;
        PenId = penId;
        Axis = axis;
        Value = value;
    }
}
