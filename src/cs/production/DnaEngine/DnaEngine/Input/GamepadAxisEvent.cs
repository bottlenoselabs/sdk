// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct GamepadAxisEvent
{
    public readonly Gamepad Gamepad;

    public readonly GamepadAxis Axis;

    public readonly float Value;

    public readonly short RawValue;

    internal GamepadAxisEvent(
        Gamepad gamepad,
        GamepadAxis axis,
        short rawValue)
    {
        Gamepad = gamepad;
        Axis = axis;
        Value = Joystick.NormalizeAxis(rawValue);
        RawValue = rawValue;
    }
}
