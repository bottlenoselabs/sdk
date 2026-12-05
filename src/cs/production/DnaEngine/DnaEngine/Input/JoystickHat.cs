// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines the directions that a hat of a <see cref="Joystick" /> is pressed in. Two at once are a diagonal.
/// </summary>
[PublicAPI]
[Flags]
public enum JoystickHat
{
    /// <summary>
    ///     It isn't pressed.
    /// </summary>
    None = 0,

    /// <summary>
    ///     Up.
    /// </summary>
    Up = 1,

    /// <summary>
    ///     Right.
    /// </summary>
    Right = 2,

    /// <summary>
    ///     Down.
    /// </summary>
    Down = 4,

    /// <summary>
    ///     Left.
    /// </summary>
    Left = 8
}
