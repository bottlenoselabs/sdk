// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct JoystickButtonEvent
{
    public readonly Joystick Joystick;

    public readonly int Button;

    public readonly bool IsDown;

    internal JoystickButtonEvent(
        Joystick joystick,
        int button,
        bool isDown)
    {
        Joystick = joystick;
        Button = button;
        IsDown = isDown;
    }
}
