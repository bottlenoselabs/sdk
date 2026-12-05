// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     What's the same for all keyboards. When a button is pressed or released, <see cref="Application.OnKeyDown" /> or
///     <see cref="Application.OnKeyUp" /> is called.
/// </summary>
[PublicAPI]
public static unsafe class Keyboard
{
    /// <summary>
    ///     Gets or sets a value indicating whether Windows tells the keyboards apart: without it, <see cref="KeyboardEvent.KeyboardId" /> is 0
    ///     there. Keys arrive in another way then, so only turn it on while it's needed. It changes nothing on other systems.
    /// </summary>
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

    /// <summary>
    ///     Gets a value indicating whether a button is held down now, such as to walk while it is. For what happens once when it's pressed, use
    ///     <see cref="Application.OnKeyDown" />: a button that's pressed and released between two frames is never down here.
    /// </summary>
    /// <param name="button">The button. With several keyboards, it's the same one on any of them.</param>
    /// <returns>
    ///     <c>true</c> if it's down; otherwise, <c>false</c>, also while the application's windows don't have the focus.
    /// </returns>
    public static bool IsButtonDown(KeyboardButton button)
    {
        return Application._current?.IsButtonDown(button) ?? false;
    }

    /// <summary>
    ///     Gets the key of a button in the user's keyboard layout.
    /// </summary>
    /// <param name="button">The button.</param>
    /// <param name="modifiers">
    ///     What's pressed with it. With shift, it's the character that's typed, such as 'A' instead of <see cref="KeyboardKey.A" />, which is 'a'.
    /// </param>
    /// <returns>The key, or <see cref="KeyboardKey.Unknown" /> if the button has none.</returns>
    public static KeyboardKey GetKey(KeyboardButton button, KeyboardModifiers modifiers = KeyboardModifiers.None)
    {
        var sdlModifiers = new SDL_Keymod { Data = (ushort)modifiers };
        return (KeyboardKey)SDL_GetKeyFromScancode((SDL_Scancode)button, sdlModifiers, key_event: false).Data;
    }

    /// <summary>
    ///     Attempts to get the button of a key in the user's keyboard layout, such as to find out how someone can type a character.
    /// </summary>
    /// <param name="key">The key, or a character: <c>(KeyboardKey)'!'</c>.</param>
    /// <param name="button">The button.</param>
    /// <param name="modifiers">What has to be pressed with it.</param>
    /// <returns><c>true</c> if a button has the key; otherwise, <c>false</c>.</returns>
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
