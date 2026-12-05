// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines the buttons on a keyboard based on the QWERTY (EN-US) keyboard layout.
/// </summary>
/// <remarks>
///     <para>
///         Use <see cref="KeyboardButton" /> for when you want the physical location of a key independent of the
///         layout. For example, comparing the physical layout of a French keyboard and an English keyboard, the
///         location of the keys "WASD" on the English keyboard would be same location for the "ZQSD" keys on the French
///         keyboard.
///     </para>
///     <para>
///         The numbers are those of SDL's scancodes. Rare buttons, such as those for media, have no name here, but still their number.
///     </para>
/// </remarks>
[PublicAPI]
public enum KeyboardButton
{
    /// <summary>
    ///     Unknown keyboard button.
    /// </summary>
    Unknown = 0,

    /// <summary>
    ///     The 'A' button.
    /// </summary>
    A = 4,

    /// <summary>
    ///     The 'B' button.
    /// </summary>
    B = 5,

    /// <summary>
    ///     The 'C' button.
    /// </summary>
    C = 6,

    /// <summary>
    ///     The 'D' button.
    /// </summary>
    D = 7,

    /// <summary>
    ///     The 'E' button.
    /// </summary>
    E = 8,

    /// <summary>
    ///     The 'F' button.
    /// </summary>
    F = 9,

    /// <summary>
    ///     The 'G' button.
    /// </summary>
    G = 10,

    /// <summary>
    ///     The 'H' button.
    /// </summary>
    H = 11,

    /// <summary>
    ///     The 'I' button.
    /// </summary>
    I = 12,

    /// <summary>
    ///     The 'J' button.
    /// </summary>
    J = 13,

    /// <summary>
    ///     The 'K' button.
    /// </summary>
    K = 14,

    /// <summary>
    ///     The 'L' button.
    /// </summary>
    L = 15,

    /// <summary>
    ///     The 'M' button.
    /// </summary>
    M = 16,

    /// <summary>
    ///     The 'N' button.
    /// </summary>
    N = 17,

    /// <summary>
    ///     The 'O' button.
    /// </summary>
    O = 18,

    /// <summary>
    ///     The 'P' button.
    /// </summary>
    P = 19,

    /// <summary>
    ///     The 'Q' button.
    /// </summary>
    Q = 20,

    /// <summary>
    ///     The 'R' button.
    /// </summary>
    R = 21,

    /// <summary>
    ///     The 'S' button.
    /// </summary>
    S = 22,

    /// <summary>
    ///     The 'T' button.
    /// </summary>
    T = 23,

    /// <summary>
    ///     The 'U' button.
    /// </summary>
    U = 24,

    /// <summary>
    ///     The 'V' button.
    /// </summary>
    V = 25,

    /// <summary>
    ///     The 'W' button.
    /// </summary>
    W = 26,

    /// <summary>
    ///     The 'X' button.
    /// </summary>
    X = 27,

    /// <summary>
    ///     The 'Y' button.
    /// </summary>
    Y = 28,

    /// <summary>
    ///     The 'Z' button.
    /// </summary>
    Z = 29,

    /// <summary>
    ///     The '1' button above the letters.
    /// </summary>
    Number1 = 30,

    /// <summary>
    ///     The '2' button above the letters.
    /// </summary>
    Number2 = 31,

    /// <summary>
    ///     The '3' button above the letters.
    /// </summary>
    Number3 = 32,

    /// <summary>
    ///     The '4' button above the letters.
    /// </summary>
    Number4 = 33,

    /// <summary>
    ///     The '5' button above the letters.
    /// </summary>
    Number5 = 34,

    /// <summary>
    ///     The '6' button above the letters.
    /// </summary>
    Number6 = 35,

    /// <summary>
    ///     The '7' button above the letters.
    /// </summary>
    Number7 = 36,

    /// <summary>
    ///     The '8' button above the letters.
    /// </summary>
    Number8 = 37,

    /// <summary>
    ///     The '9' button above the letters.
    /// </summary>
    Number9 = 38,

    /// <summary>
    ///     The '0' button above the letters.
    /// </summary>
    Number0 = 39,

    /// <summary>
    ///     The return, or enter button.
    /// </summary>
    Return = 40,

    /// <summary>
    ///     The escape button.
    /// </summary>
    Escape = 41,

    /// <summary>
    ///     The backspace button.
    /// </summary>
    Backspace = 42,

    /// <summary>
    ///     The tab button.
    /// </summary>
    Tab = 43,

    /// <summary>
    ///     The space button.
    /// </summary>
    Space = 44,

    /// <summary>
    ///     The '-' button.
    /// </summary>
    Minus = 45,

    /// <summary>
    ///     The '=' button.
    /// </summary>
    Equals = 46,

    /// <summary>
    ///     The '[' button.
    /// </summary>
    LeftBracket = 47,

    /// <summary>
    ///     The ']' button.
    /// </summary>
    RightBracket = 48,

    /// <summary>
    ///     The '\' button.
    /// </summary>
    Backslash = 49,

    /// <summary>
    ///     The button next to return on some ISO keyboards, which SDL usually reports as <see cref="Backslash" />.
    /// </summary>
    NonUsHash = 50,

    /// <summary>
    ///     The ';' button.
    /// </summary>
    SemiColon = 51,

    /// <summary>
    ///     The ''' button.
    /// </summary>
    Apostrophe = 52,

    /// <summary>
    ///     The '`' button.
    /// </summary>
    Grave = 53,

    /// <summary>
    ///     The ',' button.
    /// </summary>
    Comma = 54,

    /// <summary>
    ///     The '.' button.
    /// </summary>
    Period = 55,

    /// <summary>
    ///     The '/' button.
    /// </summary>
    Slash = 56,

    /// <summary>
    ///     The caps lock button.
    /// </summary>
    CapsLock = 57,

    /// <summary>
    ///     The F1 button.
    /// </summary>
    F1 = 58,

    /// <summary>
    ///     The F2 button.
    /// </summary>
    F2 = 59,

    /// <summary>
    ///     The F3 button.
    /// </summary>
    F3 = 60,

    /// <summary>
    ///     The F4 button.
    /// </summary>
    F4 = 61,

    /// <summary>
    ///     The F5 button.
    /// </summary>
    F5 = 62,

    /// <summary>
    ///     The F6 button.
    /// </summary>
    F6 = 63,

    /// <summary>
    ///     The F7 button.
    /// </summary>
    F7 = 64,

    /// <summary>
    ///     The F8 button.
    /// </summary>
    F8 = 65,

    /// <summary>
    ///     The F9 button.
    /// </summary>
    F9 = 66,

    /// <summary>
    ///     The F10 button.
    /// </summary>
    F10 = 67,

    /// <summary>
    ///     The F11 button.
    /// </summary>
    F11 = 68,

    /// <summary>
    ///     The F12 button.
    /// </summary>
    F12 = 69,

    /// <summary>
    ///     The print screen button.
    /// </summary>
    PrintScreen = 70,

    /// <summary>
    ///     The scroll lock button.
    /// </summary>
    ScrollLock = 71,

    /// <summary>
    ///     The pause button.
    /// </summary>
    Pause = 72,

    /// <summary>
    ///     The insert button.
    /// </summary>
    Insert = 73,

    /// <summary>
    ///     The home button.
    /// </summary>
    Home = 74,

    /// <summary>
    ///     The page up button.
    /// </summary>
    PageUp = 75,

    /// <summary>
    ///     The delete button.
    /// </summary>
    Delete = 76,

    /// <summary>
    ///     The end button.
    /// </summary>
    End = 77,

    /// <summary>
    ///     The page down button.
    /// </summary>
    PageDown = 78,

    /// <summary>
    ///     The right button.
    /// </summary>
    Right = 79,

    /// <summary>
    ///     The left button.
    /// </summary>
    Left = 80,

    /// <summary>
    ///     The down button.
    /// </summary>
    Down = 81,

    /// <summary>
    ///     The up button.
    /// </summary>
    Up = 82,

    /// <summary>
    ///     The num lock clear button.
    /// </summary>
    NumLockClear = 83,

    /// <summary>
    ///     The divide button of the key pad.
    /// </summary>
    KeyPadDivide = 84,

    /// <summary>
    ///     The multiply button of the key pad.
    /// </summary>
    KeyPadMultiply = 85,

    /// <summary>
    ///     The minus button of the key pad.
    /// </summary>
    KeyPadMinus = 86,

    /// <summary>
    ///     The plus button of the key pad.
    /// </summary>
    KeyPadPlus = 87,

    /// <summary>
    ///     The enter button of the key pad.
    /// </summary>
    KeyPadEnter = 88,

    /// <summary>
    ///     The 1 button of the key pad.
    /// </summary>
    KeyPadNumber1 = 89,

    /// <summary>
    ///     The 2 button of the key pad.
    /// </summary>
    KeyPadNumber2 = 90,

    /// <summary>
    ///     The 3 button of the key pad.
    /// </summary>
    KeyPadNumber3 = 91,

    /// <summary>
    ///     The 4 button of the key pad.
    /// </summary>
    KeyPadNumber4 = 92,

    /// <summary>
    ///     The 5 button of the key pad.
    /// </summary>
    KeyPadNumber5 = 93,

    /// <summary>
    ///     The 6 button of the key pad.
    /// </summary>
    KeyPadNumber6 = 94,

    /// <summary>
    ///     The 7 button of the key pad.
    /// </summary>
    KeyPadNumber7 = 95,

    /// <summary>
    ///     The 8 button of the key pad.
    /// </summary>
    KeyPadNumber8 = 96,

    /// <summary>
    ///     The 9 button of the key pad.
    /// </summary>
    KeyPadNumber9 = 97,

    /// <summary>
    ///     The 0 button of the key pad.
    /// </summary>
    KeyPadNumber0 = 98,

    /// <summary>
    ///     The period button of the key pad.
    /// </summary>
    KeyPadPeriod = 99,

    /// <summary>
    ///     The button between the left shift and 'Z' on ISO keyboards.
    /// </summary>
    NonUsBackslash = 100,

    /// <summary>
    ///     The application button.
    /// </summary>
    Application = 101,

    /// <summary>
    ///     The power button.
    /// </summary>
    Power = 102,

    /// <summary>
    ///     The equals button of the key pad.
    /// </summary>
    KeyPadEquals = 103,

    /// <summary>
    ///     The F13 button.
    /// </summary>
    F13 = 104,

    /// <summary>
    ///     The F14 button.
    /// </summary>
    F14 = 105,

    /// <summary>
    ///     The F15 button.
    /// </summary>
    F15 = 106,

    /// <summary>
    ///     The F16 button.
    /// </summary>
    F16 = 107,

    /// <summary>
    ///     The F17 button.
    /// </summary>
    F17 = 108,

    /// <summary>
    ///     The F18 button.
    /// </summary>
    F18 = 109,

    /// <summary>
    ///     The F19 button.
    /// </summary>
    F19 = 110,

    /// <summary>
    ///     The F20 button.
    /// </summary>
    F20 = 111,

    /// <summary>
    ///     The F21 button.
    /// </summary>
    F21 = 112,

    /// <summary>
    ///     The F22 button.
    /// </summary>
    F22 = 113,

    /// <summary>
    ///     The F23 button.
    /// </summary>
    F23 = 114,

    /// <summary>
    ///     The F24 button.
    /// </summary>
    F24 = 115,

    /// <summary>
    ///     The execute button.
    /// </summary>
    Execute = 116,

    /// <summary>
    ///     The help button.
    /// </summary>
    Help = 117,

    /// <summary>
    ///     The menu button.
    /// </summary>
    Menu = 118,

    /// <summary>
    ///     The select button.
    /// </summary>
    Select = 119,

    /// <summary>
    ///     The stop button.
    /// </summary>
    Stop = 120,

    /// <summary>
    ///     The again button.
    /// </summary>
    Again = 121,

    /// <summary>
    ///     The undo button.
    /// </summary>
    Undo = 122,

    /// <summary>
    ///     The cut button.
    /// </summary>
    Cut = 123,

    /// <summary>
    ///     The copy button.
    /// </summary>
    Copy = 124,

    /// <summary>
    ///     The paste button.
    /// </summary>
    Paste = 125,

    /// <summary>
    ///     The find button.
    /// </summary>
    Find = 126,

    /// <summary>
    ///     The mute button.
    /// </summary>
    Mute = 127,

    /// <summary>
    ///     The volume up button.
    /// </summary>
    VolumeUp = 128,

    /// <summary>
    ///     The volume down button.
    /// </summary>
    VolumeDown = 129,

    /// <summary>
    ///     The comma button of the key pad.
    /// </summary>
    KeyPadComma = 133,

    /// <summary>
    ///     The left control button.
    /// </summary>
    LeftControl = 224,

    /// <summary>
    ///     The left shift button.
    /// </summary>
    LeftShift = 225,

    /// <summary>
    ///     The left alt button.
    /// </summary>
    LeftAlt = 226,

    /// <summary>
    ///     The left Windows button, or command on macOS.
    /// </summary>
    LeftGui = 227,

    /// <summary>
    ///     The right control button.
    /// </summary>
    RightControl = 228,

    /// <summary>
    ///     The right shift button.
    /// </summary>
    RightShift = 229,

    /// <summary>
    ///     The right alt button.
    /// </summary>
    RightAlt = 230,

    /// <summary>
    ///     The right Windows button, or command on macOS.
    /// </summary>
    RightGui = 231
}
