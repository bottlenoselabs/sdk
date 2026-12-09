// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct GamepadButtonEvent
{
    public readonly Gamepad Gamepad;

    public readonly GamepadButton Button;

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
