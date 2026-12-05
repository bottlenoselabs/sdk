// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A stick or a trigger of a <see cref="Gamepad" /> moved.
/// </summary>
[PublicAPI]
public readonly record struct GamepadAxisEvent
{
    /// <summary>
    ///     The gamepad.
    /// </summary>
    public readonly Gamepad Gamepad;

    /// <summary>
    ///     What moved.
    /// </summary>
    public readonly GamepadAxis Axis;

    /// <summary>
    ///     Where it is now, from -1 to 1. A trigger goes from 0 to 1.
    /// </summary>
    public readonly float Value;

    /// <summary>
    ///     SDL's own number for <see cref="Value" />, from -32768 to 32767. A trigger goes from 0.
    /// </summary>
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
