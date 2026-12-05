// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines the buttons of a <see cref="Gamepad" />. They're named after where they are, because what's written on them is different on each.
/// </summary>
[PublicAPI]
public enum GamepadButton
{
    /// <summary>
    ///     The bottom one of the four on the right, such as A on an Xbox gamepad, or the cross on a PlayStation one.
    /// </summary>
    South = 0,

    /// <summary>
    ///     The right one of the four on the right, such as B, or the circle.
    /// </summary>
    East = 1,

    /// <summary>
    ///     The left one of the four on the right, such as X, or the square.
    /// </summary>
    West = 2,

    /// <summary>
    ///     The top one of the four on the right, such as Y, or the triangle.
    /// </summary>
    North = 3,

    /// <summary>
    ///     The small one to the left of the center, such as View or Create.
    /// </summary>
    Back = 4,

    /// <summary>
    ///     The one with the logo in the center. The operating system can use it for itself.
    /// </summary>
    Guide = 5,

    /// <summary>
    ///     The small one to the right of the center, such as Menu or Options.
    /// </summary>
    Start = 6,

    /// <summary>
    ///     Pressing the left stick down.
    /// </summary>
    LeftStick = 7,

    /// <summary>
    ///     Pressing the right stick down.
    /// </summary>
    RightStick = 8,

    /// <summary>
    ///     The one above the left trigger.
    /// </summary>
    LeftShoulder = 9,

    /// <summary>
    ///     The one above the right trigger.
    /// </summary>
    RightShoulder = 10,

    /// <summary>
    ///     Up on the directional pad.
    /// </summary>
    DPadUp = 11,

    /// <summary>
    ///     Down on the directional pad.
    /// </summary>
    DPadDown = 12,

    /// <summary>
    ///     Left on the directional pad.
    /// </summary>
    DPadLeft = 13,

    /// <summary>
    ///     Right on the directional pad.
    /// </summary>
    DPadRight = 14,

    /// <summary>
    ///     An extra one, such as Share on an Xbox gamepad, or the microphone on a PlayStation one.
    /// </summary>
    Misc1 = 15,

    /// <summary>
    ///     The upper or only one on the back, for the right hand.
    /// </summary>
    RightPaddle1 = 16,

    /// <summary>
    ///     The upper or only one on the back, for the left hand.
    /// </summary>
    LeftPaddle1 = 17,

    /// <summary>
    ///     The lower one on the back, for the right hand.
    /// </summary>
    RightPaddle2 = 18,

    /// <summary>
    ///     The lower one on the back, for the left hand.
    /// </summary>
    LeftPaddle2 = 19,

    /// <summary>
    ///     Pressing the touchpad down.
    /// </summary>
    Touchpad = 20,

    /// <summary>
    ///     Another extra one.
    /// </summary>
    Misc2 = 21,

    /// <summary>
    ///     Another extra one.
    /// </summary>
    Misc3 = 22,

    /// <summary>
    ///     Another extra one.
    /// </summary>
    Misc4 = 23,

    /// <summary>
    ///     Another extra one.
    /// </summary>
    Misc5 = 24,

    /// <summary>
    ///     Another extra one.
    /// </summary>
    Misc6 = 25
}
