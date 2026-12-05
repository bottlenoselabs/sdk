// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines a mouse move event.
/// </summary>
[PublicAPI]
public readonly record struct MouseMoveEvent
{
    /// <summary>
    ///     The <see cref="bottlenoselabs.DnaEngine.Window" /> associated with the event.
    /// </summary>
    public readonly Window Window;

    /// <summary>
    ///     The position of the mouse relative to the <see cref="Window" /> at the time of the event.
    /// </summary>
    public readonly Vector2 Position;

    /// <summary>
    ///     The change in position of the mouse at the time of the event.
    /// </summary>
    public readonly Vector2 PositionDelta;

    /// <summary>
    ///     The button state of the mouse at the time of the event.
    /// </summary>
    public readonly MouseButtonState ButtonState;

    /// <summary>
    ///     The ID of the mouse, to tell several apart, 0 if it's unknown, or -1 if it's a finger. Some systems only know it with a
    ///     <see cref="bottlenoselabs.DnaEngine.Window.IsRelativeMouseMode">relative mouse</see>, and others have one ID for all of them.
    /// </summary>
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
