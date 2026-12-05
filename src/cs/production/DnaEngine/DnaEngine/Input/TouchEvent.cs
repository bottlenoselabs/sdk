// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A finger touched a touch screen, moved on it, or was lifted from it.
/// </summary>
[PublicAPI]
public readonly record struct TouchEvent
{
    /// <summary>
    ///     The <see cref="bottlenoselabs.DnaEngine.Window" /> associated with the event.
    /// </summary>
    public readonly Window Window;

    /// <summary>
    ///     Which finger it is, to tell several apart. It's the same from when it touches the screen until it's lifted.
    /// </summary>
    public readonly long FingerId;

    /// <summary>
    ///     The position of the finger relative to the <see cref="Window" />, in the units of <see cref="bottlenoselabs.DnaEngine.Window.Size" />.
    /// </summary>
    public readonly Vector2 Position;

    /// <summary>
    ///     How far the finger moved since its last event.
    /// </summary>
    public readonly Vector2 PositionDelta;

    /// <summary>
    ///     How hard the finger presses, from 0 to 1. Many touch screens don't measure it, and have 1.
    /// </summary>
    public readonly float Pressure;

    /// <summary>
    ///     Determines whether the system took the touch away, such as for a gesture of its own, so it shouldn't count as a tap. This can only be
    ///     <c>true</c> in <see cref="Application.OnTouchUp" />.
    /// </summary>
    public readonly bool IsCanceled;

    internal TouchEvent(
        Window window,
        long fingerId,
        Vector2 position,
        Vector2 positionDelta,
        float pressure,
        bool isCanceled)
    {
        Window = window;
        FingerId = fingerId;
        Position = position;
        PositionDelta = positionDelta;
        Pressure = pressure;
        IsCanceled = isCanceled;
    }
}
