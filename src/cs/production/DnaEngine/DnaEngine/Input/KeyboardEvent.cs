// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct KeyboardEvent
{
    public readonly Window Window;

    public readonly KeyboardButton Button;

    public readonly KeyboardKey Key;

    public readonly bool IsDown;

    public readonly bool IsRepeat;

    public readonly KeyboardModifiers Modifiers;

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
