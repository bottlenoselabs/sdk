// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A hat of a <see cref="Joystick" /> was pressed or released.
/// </summary>
[PublicAPI]
public readonly record struct JoystickHatEvent
{
    /// <summary>
    ///     The joystick.
    /// </summary>
    public readonly Joystick Joystick;

    /// <summary>
    ///     The hat's index.
    /// </summary>
    public readonly int Hat;

    /// <summary>
    ///     The directions that it's pressed in now.
    /// </summary>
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
