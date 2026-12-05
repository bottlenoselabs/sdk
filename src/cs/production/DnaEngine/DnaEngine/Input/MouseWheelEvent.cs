// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines a mouse wheel event.
/// </summary>
[PublicAPI]
public readonly record struct MouseWheelEvent
{
    /// <summary>
    ///     The <see cref="bottlenoselabs.DnaEngine.Window" /> associated with the event.
    /// </summary>
    public readonly Window Window;

    /// <summary>
    ///     How far the wheel is turned. Y is positive away from the user, which usually scrolls up or zooms in, and X is positive to the right.
    ///     A step of a usual wheel is 1. Others, and touchpads, send parts of it. If the user's system turns the direction around, so is this.
    /// </summary>
    public readonly Vector2 Amount;

    /// <summary>
    ///     The position of the mouse relative to the <see cref="Window" /> at the time of the event.
    /// </summary>
    public readonly Vector2 Position;

    /// <summary>
    ///     The ID of the mouse, as in <see cref="MouseMoveEvent.MouseId" />.
    /// </summary>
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
