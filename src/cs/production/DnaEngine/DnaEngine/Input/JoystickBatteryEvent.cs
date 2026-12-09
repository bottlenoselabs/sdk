// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct JoystickBatteryEvent
{
    public readonly Joystick Joystick;

    public readonly PowerState State;

    public readonly int? Percent;

    internal JoystickBatteryEvent(
        Joystick joystick,
        PowerState state,
        int? percent)
    {
        Joystick = joystick;
        State = state;
        Percent = percent;
    }
}
