// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines a keyboard event.
/// </summary>
[PublicAPI]
public readonly record struct KeyboardEvent
{
    /// <summary>
    ///     The <see cref="bottlenoselabs.DnaEngine.Window" /> associated with the event.
    /// </summary>
    public readonly Window Window;

    /// <summary>
    ///     The <see cref="KeyboardButton" /> associated with the event.
    /// </summary>
    public readonly KeyboardButton Button;

    /// <summary>
    ///     The <see cref="KeyboardKey" /> associated with the event.
    /// </summary>
    public readonly KeyboardKey Key;

    /// <summary>
    ///     Determines whether the <see cref="Button" /> associated with the event is pressed down.
    /// </summary>
    public readonly bool IsDown;

    /// <summary>
    ///     Determines whether the <see cref="Button" /> associated with the event has been pressed down continuously.
    /// </summary>
    public readonly bool IsRepeat;

    /// <summary>
    ///     The modifiers, such as shift, that are down at the time of the event.
    /// </summary>
    public readonly KeyboardModifiers Modifiers;

    /// <summary>
    ///     The ID of the keyboard, to tell several apart, or 0 if it's unknown. On Windows it's only known with
    ///     <see cref="Keyboard.IsToldApartOnWindows" />.
    /// </summary>
    public readonly int KeyboardId;

    internal KeyboardEvent(
        Window window,
        KeyboardButton button,
        KeyboardKey key,
        bool isDown,
        bool isRepeat,
        KeyboardModifiers modifiers,
        int keyboardId)
    {
        Window = window;
        Button = button;
        Key = key;
        IsDown = isDown;
        IsRepeat = isRepeat;
        Modifiers = modifiers;
        KeyboardId = keyboardId;
    }
}
