// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public static unsafe class Keyboard
{
    public static bool IsToldApartOnWindows
    {
        get => SDL_GetHintBoolean(SDL_HINT_WINDOWS_RAW_KEYBOARD, false);
        set
        {
            if (!SDL_SetHint(SDL_HINT_WINDOWS_RAW_KEYBOARD, value ? (CString)"1"u8 : (CString)"0"u8))
            {
                Error.NativeFunctionFailed(nameof(SDL_SetHint));
            }
        }
    }

    public static bool IsButtonDown(KeyboardButton button)
    {
        return Application._current?.IsButtonDown(button) ?? false;
    }

    public static KeyboardKey GetKey(KeyboardButton button, KeyboardModifiers modifiers = KeyboardModifiers.None)
    {
        var sdlModifiers = new SDL_Keymod { Data = (ushort)modifiers };
        return (KeyboardKey)SDL_GetKeyFromScancode((SDL_Scancode)button, sdlModifiers, key_event: false).Data;
    }

    public static bool TryGetButton(
        KeyboardKey key,
        out KeyboardButton button,
        out KeyboardModifiers modifiers)
    {
        SDL_Keymod sdlModifiers = default;
        button = (KeyboardButton)SDL_GetScancodeFromKey(new SDL_Keycode { Data = (uint)key }, &sdlModifiers);
        modifiers = (KeyboardModifiers)sdlModifiers.Data;
        return button != KeyboardButton.Unknown;
    }
}
