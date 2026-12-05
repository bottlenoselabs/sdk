// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A button of a <see cref="Gamepad" /> was pressed or released.
/// </summary>
[PublicAPI]
public readonly record struct GamepadButtonEvent
{
    /// <summary>
    ///     The gamepad.
    /// </summary>
    public readonly Gamepad Gamepad;

    /// <summary>
    ///     The button.
    /// </summary>
    public readonly GamepadButton Button;

    /// <summary>
    ///     Determines whether the button is pressed down.
    /// </summary>
    public readonly bool IsDown;

    internal GamepadButtonEvent(
        Gamepad gamepad,
        GamepadButton button,
        bool isDown)
    {
        Gamepad = gamepad;
        Button = button;
        IsDown = isDown;
    }
}
