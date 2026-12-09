// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct JoystickBallEvent
{
    public readonly Joystick Joystick;

    public readonly int Ball;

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
