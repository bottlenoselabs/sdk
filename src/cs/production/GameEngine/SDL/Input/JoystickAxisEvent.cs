// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL;

/// <summary>
///     An axis of a <see cref="Joystick" /> moved.
/// </summary>
[PublicAPI]
public readonly record struct JoystickAxisEvent
{
    /// <summary>
    ///     The joystick.
    /// </summary>
    public readonly Joystick Joystick;

    /// <summary>
    ///     The axis's index.
    /// </summary>
    public readonly int Axis;

    /// <summary>
    ///     Where it is now, from -1 to 1.
    /// </summary>
    public readonly float Value;

    internal JoystickAxisEvent(
        Joystick joystick,
        int axis,
        float value)
    {
        Joystick = joystick;
        Axis = axis;
        Value = value;
    }
}
