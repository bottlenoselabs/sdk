// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines what moves on a <see cref="Gamepad" />: each direction of its sticks, and its triggers.
/// </summary>
[PublicAPI]
public enum GamepadAxis
{
    /// <summary>
    ///     The left stick, from -1, left, to 1, right.
    /// </summary>
    LeftX = 0,

    /// <summary>
    ///     The left stick, from -1, up, to 1, down.
    /// </summary>
    LeftY = 1,

    /// <summary>
    ///     The right stick, from -1, left, to 1, right.
    /// </summary>
    RightX = 2,

    /// <summary>
    ///     The right stick, from -1, up, to 1, down.
    /// </summary>
    RightY = 3,

    /// <summary>
    ///     The left trigger, from 0, released, to 1.
    /// </summary>
    LeftTrigger = 4,

    /// <summary>
    ///     The right trigger, from 0, released, to 1.
    /// </summary>
    RightTrigger = 5
}
