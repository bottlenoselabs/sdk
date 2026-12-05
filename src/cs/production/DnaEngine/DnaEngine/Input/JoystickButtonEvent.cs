// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A button of a <see cref="Joystick" /> was pressed or released.
/// </summary>
[PublicAPI]
public readonly record struct JoystickButtonEvent
{
    /// <summary>
    ///     The joystick.
    /// </summary>
    public readonly Joystick Joystick;

    /// <summary>
    ///     The button's index.
    /// </summary>
    public readonly int Button;

    /// <summary>
    ///     Determines whether the button is pressed down.
    /// </summary>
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
