// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct PenMoveEvent
{
    public readonly Window Window;

    public readonly int PenId;

    public readonly Vector2 Position;

    public readonly bool IsDown;

    internal PenMoveEvent(
        Window window,
        int penId,
        Vector2 position,
        bool isDown)
    {
        Window = window;
        PenId = penId;
        Position = position;
        IsDown = isDown;
    }
}
