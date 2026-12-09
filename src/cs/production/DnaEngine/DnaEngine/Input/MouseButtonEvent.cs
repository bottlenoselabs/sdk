// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct MouseButtonEvent
{
    public readonly Window Window;

    public readonly MouseButton MouseButton;

    public readonly bool IsDown;

    public readonly int ClicksCount;

    public readonly Vector2 Position;

    public readonly int MouseId;

    internal MouseButtonEvent(
        Window window,
        MouseButton button,
        bool isDown,
        int clicksCount,
        Vector2 position,
        int mouseId)
    {
        Window = window;
        MouseButton = button;
        IsDown = isDown;
        ClicksCount = clicksCount;
        Position = position;
        MouseId = mouseId;
    }
}
