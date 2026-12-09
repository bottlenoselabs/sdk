// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct JoystickAxisEvent
{
    public readonly Joystick Joystick;

    public readonly int Axis;

    public readonly float Value;

    public readonly short RawValue;

    internal JoystickAxisEvent(
        Joystick joystick,
        int axis,
        short rawValue)
    {
        Joystick = joystick;
        Axis = axis;
        Value = Joystick.NormalizeAxis(rawValue);
        RawValue = rawValue;
    }
}
