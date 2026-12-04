// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL;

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

    internal GamepadAxisEvent(
        Gamepad gamepad,
        GamepadAxis axis,
        float value)
    {
        Gamepad = gamepad;
        Axis = axis;
        Value = value;
    }
}
