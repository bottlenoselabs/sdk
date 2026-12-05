// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A ball of a <see cref="Joystick" /> was turned.
/// </summary>
[PublicAPI]
public readonly record struct JoystickBallEvent
{
    /// <summary>
    ///     The joystick.
    /// </summary>
    public readonly Joystick Joystick;

    /// <summary>
    ///     The ball's index.
    /// </summary>
    public readonly int Ball;

    /// <summary>
    ///     How far it was turned.
    /// </summary>
    public readonly Vector2 PositionDelta;

    internal JoystickBallEvent(
        Joystick joystick,
        int ball,
        Vector2 positionDelta)
    {
        Joystick = joystick;
        Ball = ball;
        PositionDelta = positionDelta;
    }
}
