// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1028

[PublicAPI]
public enum KeyboardKey : uint
{
    Unknown = 0x00000000u,

    Return = 0x0000000du,

    Escape = 0x0000001bu,

    Backspace = 0x00000008u,

    Tab = 0x00000009u,

    Space = 0x00000020u,

    Exclaim = 0x00000021u,

    DoubleApostrophe = 0x00000022u,

    Hash = 0x00000023u,

    Dollar = 0x00000024u,

    Percent = 0x00000025u,

    Ampersand = 0x00000026u,

    Apostrophe = 0x00000027u,

    LeftParenthesis = 0x00000028u,

    RightParenthesis = 0x00000029u,

    Asterisk = 0x0000002au,

    Plus = 0x0000002bu,

    Comma = 0x0000002cu,

    Minus = 0x0000002du,

    Period = 0x0000002eu,

    Slash = 0x0000002fu,

    Number0 = 0x00000030u,

    Number1 = 0x00000031u,

    Number2 = 0x00000032u,

    Number3 = 0x00000033u,

    Number4 = 0x00000034u,

    Number5 = 0x00000035u,

    Number6 = 0x00000036u,

    Number7 = 0x00000037u,

    Number8 = 0x00000038u,

    Number9 = 0x00000039u,

    Colon = 0x0000003au,

    SemiColon = 0x0000003bu,

    Less = 0x0000003cu,

    Equals = 0x0000003du,

    Greater = 0x0000003eu,

    Question = 0x0000003fu,

    At = 0x00000040u,

    LeftBracket = 0x0000005bu,

    Backslash = 0x0000005cu,

    RightBracket = 0x0000005du,

    Caret = 0x0000005eu,

    Underscore = 0x0000005fu,

    Grave = 0x00000060u,

    A = 0x00000061u,

    B = 0x00000062u,

    C = 0x00000063u,

    D = 0x00000064u,

    E = 0x00000065u,

    F = 0x00000066u,

    G = 0x00000067u,

    H = 0x00000068u,

    I = 0x00000069u,

    J = 0x0000006au,

    K = 0x0000006bu,

    L = 0x0000006cu,

    M = 0x0000006du,

    N = 0x0000006eu,

    O = 0x0000006fu,

    P = 0x00000070u,

    Q = 0x00000071u,

    R = 0x00000072u,

    S = 0x00000073u,

    T = 0x00000074u,

    U = 0x00000075u,

    V = 0x00000076u,

    W = 0x00000077u,

    X = 0x00000078u,

    Y = 0x00000079u,

    Z = 0x0000007au,

    LeftBrace = 0x0000007bu,

    Pipe = 0x0000007cu,

    RightBrace = 0x0000007du,

    Tilde = 0x0000007eu,

    Delete = 0x0000007fu,

    PlusMinus = 0x000000b1u,

    CapsLock = 0x40000039u,

    F1 = 0x4000003au,

    F2 = 0x4000003bu,

    F3 = 0x4000003cu,

    F4 = 0x4000003du,

    F5 = 0x4000003eu,

    F6 = 0x4000003fu,

    F7 = 0x40000040u,

    F8 = 0x40000041u,

    F9 = 0x40000042u,

    F10 = 0x40000043u,

    F11 = 0x40000044u,

    F12 = 0x40000045u,

    PrintScreen = 0x40000046u,

    ScrollLock = 0x40000047u,

    Pause = 0x40000048u,

    Insert = 0x40000049u,

    Home = 0x4000004au,

    PageUp = 0x4000004bu,

    End = 0x4000004du,

    PageDown = 0x4000004eu,

    Right = 0x4000004fu,

    Left = 0x40000050u,

    Down = 0x40000051u,

    Up = 0x40000052u,

    NumLockClear = 0x40000053u,

    KeyPadDivide = 0x40000054u,

    KeyPadMultiply = 0x40000055u,

    KeyPadMinus = 0x40000056u,

    KeyPadPlus = 0x40000057u,

    KeyPadEnter = 0x40000058u,

    KeyPadNumber1 = 0x40000059u,

    KeyPadNumber2 = 0x4000005au,

    KeyPadNumber3 = 0x4000005bu,

    KeyPadNumber4 = 0x4000005cu,

    KeyPadNumber5 = 0x4000005du,

    KeyPadNumber6 = 0x4000005eu,

    KeyPadNumber7 = 0x4000005fu,

    KeyPadNumber8 = 0x40000060u,

    KeyPadNumber9 = 0x40000061u,

    KeyPadNumber0 = 0x40000062u,

    KeyPadPeriod = 0x40000063u,

    Application = 0x40000065u,

    Power = 0x40000066u,

    KeyPadEquals = 0x40000067u,

    F13 = 0x40000068u,

    F14 = 0x40000069u,

    F15 = 0x4000006au,

    F16 = 0x4000006bu,

    F17 = 0x4000006cu,

    F18 = 0x4000006du,

    F19 = 0x4000006eu,

    F20 = 0x4000006fu,

    F21 = 0x40000070u,

    F22 = 0x40000071u,

    F23 = 0x40000072u,

    F24 = 0x40000073u,

    Execute = 0x40000074u,

    Help = 0x40000075u,

    Menu = 0x40000076u,

    Select = 0x40000077u,

    Stop = 0x40000078u,

    Again = 0x40000079u,

    Undo = 0x4000007au,

    Cut = 0x4000007bu,

    Copy = 0x4000007cu,

    Paste = 0x4000007du,

    Find = 0x4000007eu,

    Mute = 0x4000007fu,

    VolumeUp = 0x40000080u,

    VolumeDown = 0x40000081u,

    KeyPadComma = 0x40000085u,

    LeftControl = 0x400000e0u,

    LeftShift = 0x400000e1u,

    LeftAlt = 0x400000e2u,

    LeftGui = 0x400000e3u,

    RightControl = 0x400000e4u,

    RightShift = 0x400000e5u,

    RightAlt = 0x400000e6u,

    RightGui = 0x400000e7u
}
