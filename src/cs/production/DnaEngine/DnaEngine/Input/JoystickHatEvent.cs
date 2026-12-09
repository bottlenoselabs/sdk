// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct JoystickHatEvent
{
    public readonly Joystick Joystick;

    public readonly int Hat;

    public readonly JoystickHat Value;

    internal JoystickHatEvent(
        Joystick joystick,
        int hat,
        JoystickHat value)
    {
        Joystick = joystick;
        Hat = hat;
        Value = value;
    }
}
