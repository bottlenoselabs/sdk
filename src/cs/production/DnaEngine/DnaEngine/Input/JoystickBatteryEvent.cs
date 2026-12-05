// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The battery of a <see cref="Joystick" /> changed.
/// </summary>
[PublicAPI]
public readonly record struct JoystickBatteryEvent
{
    /// <summary>
    ///     The joystick.
    /// </summary>
    public readonly Joystick Joystick;

    /// <summary>
    ///     Where it gets its power from.
    /// </summary>
    public readonly PowerState State;

    /// <summary>
    ///     How full the battery is, from 0 to 100, or <c>null</c> if that isn't known.
    /// </summary>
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
