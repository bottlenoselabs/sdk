// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct MouseMoveEvent
{
    public readonly Window Window;

    public readonly Vector2 Position;

    public readonly Vector2 PositionDelta;

    public readonly MouseButtonState ButtonState;

    public readonly int MouseId;

    internal MouseMoveEvent(
        Window window,
        Vector2 position,
        Vector2 positionDelta,
        MouseButtonState buttonState,
        int mouseId)
    {
        Window = window;
        Position = position;
        PositionDelta = positionDelta;
        ButtonState = buttonState;
        MouseId = mouseId;
    }
}
