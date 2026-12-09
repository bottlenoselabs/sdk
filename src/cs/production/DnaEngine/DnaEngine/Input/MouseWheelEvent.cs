// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct MouseWheelEvent
{
    public readonly Window Window;

    public readonly Vector2 Amount;

    public readonly Vector2 Position;

    public readonly int MouseId;

    internal MouseWheelEvent(
        Window window,
        Vector2 amount,
        Vector2 position,
        int mouseId)
    {
        Window = window;
        Amount = amount;
        Position = position;
        MouseId = mouseId;
    }
}
