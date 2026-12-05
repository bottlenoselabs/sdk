// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines the keys that change what the others do, such as shift, and the locks.
/// </summary>
[PublicAPI]
[Flags]
public enum KeyboardModifiers
{
    /// <summary>
    ///     No modifier.
    /// </summary>
    None = 0,

    /// <summary>
    ///     The left shift.
    /// </summary>
    LeftShift = 0x1,

    /// <summary>
    ///     The right shift.
    /// </summary>
    RightShift = 0x2,

    /// <summary>
    ///     The left control.
    /// </summary>
    LeftControl = 0x40,

    /// <summary>
    ///     The right control.
    /// </summary>
    RightControl = 0x80,

    /// <summary>
    ///     The left alt, or option on macOS.
    /// </summary>
    LeftAlt = 0x100,

    /// <summary>
    ///     The right alt, or option on macOS.
    /// </summary>
    RightAlt = 0x200,

    /// <summary>
    ///     The left Windows key, or command on macOS.
    /// </summary>
    LeftGui = 0x400,

    /// <summary>
    ///     The right Windows key, or command on macOS.
    /// </summary>
    RightGui = 0x800,

    /// <summary>
    ///     Num lock is on.
    /// </summary>
    NumLock = 0x1000,

    /// <summary>
    ///     Caps lock is on.
    /// </summary>
    CapsLock = 0x2000,

    /// <summary>
    ///     AltGr, on layouts that have it.
    /// </summary>
    AltGr = 0x4000,

    /// <summary>
    ///     Scroll lock is on.
    /// </summary>
    ScrollLock = 0x8000,

    /// <summary>
    ///     Both shifts. To know if one of them is down, use <c>(modifiers &amp; KeyboardModifiers.Shift) != 0</c>.
    /// </summary>
    Shift = LeftShift | RightShift,

    /// <summary>
    ///     Both controls. To know if one of them is down, use <c>(modifiers &amp; KeyboardModifiers.Control) != 0</c>.
    /// </summary>
    Control = LeftControl | RightControl,

    /// <summary>
    ///     Both alts. To know if one of them is down, use <c>(modifiers &amp; KeyboardModifiers.Alt) != 0</c>.
    /// </summary>
    Alt = LeftAlt | RightAlt,

    /// <summary>
    ///     Both Windows or command keys. To know if one of them is down, use <c>(modifiers &amp; KeyboardModifiers.Gui) != 0</c>.
    /// </summary>
    Gui = LeftGui | RightGui
}
