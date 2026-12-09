// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[Flags]
public enum KeyboardModifiers
{
    None = 0,

    LeftShift = 0x1,

    RightShift = 0x2,

    LeftControl = 0x40,

    RightControl = 0x80,

    LeftAlt = 0x100,

    RightAlt = 0x200,

    LeftGui = 0x400,

    RightGui = 0x800,

    NumLock = 0x1000,

    CapsLock = 0x2000,

    AltGr = 0x4000,

    ScrollLock = 0x8000,

    Shift = LeftShift | RightShift,

    Control = LeftControl | RightControl,

    Alt = LeftAlt | RightAlt,

    Gui = LeftGui | RightGui
}
