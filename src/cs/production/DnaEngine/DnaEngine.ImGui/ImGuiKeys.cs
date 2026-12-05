// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.ImGui;

// Which ImGui key an SDL key is
internal static class ImGuiKeys
{
    public static ImGuiKey Get(KeyboardKey key, SDL_Scancode scancode)
    {
        // Where the key is on the keyboard, because without Num Lock the keypad's keys are Home, End, and so on
        var keypadKey = scancode switch
        {
            SDL_Scancode.SDL_SCANCODE_KP_0 => ImGuiKey.ImGuiKey_Keypad0,
            >= SDL_Scancode.SDL_SCANCODE_KP_1 and <= SDL_Scancode.SDL_SCANCODE_KP_9 =>
                ImGuiKey.ImGuiKey_Keypad1 + (scancode - SDL_Scancode.SDL_SCANCODE_KP_1),
            SDL_Scancode.SDL_SCANCODE_KP_PERIOD => ImGuiKey.ImGuiKey_KeypadDecimal,
            SDL_Scancode.SDL_SCANCODE_KP_DIVIDE => ImGuiKey.ImGuiKey_KeypadDivide,
            SDL_Scancode.SDL_SCANCODE_KP_MULTIPLY => ImGuiKey.ImGuiKey_KeypadMultiply,
            SDL_Scancode.SDL_SCANCODE_KP_MINUS => ImGuiKey.ImGuiKey_KeypadSubtract,
            SDL_Scancode.SDL_SCANCODE_KP_PLUS => ImGuiKey.ImGuiKey_KeypadAdd,
            SDL_Scancode.SDL_SCANCODE_KP_ENTER => ImGuiKey.ImGuiKey_KeypadEnter,
            SDL_Scancode.SDL_SCANCODE_KP_EQUALS => ImGuiKey.ImGuiKey_KeypadEqual,
            _ => ImGuiKey.ImGuiKey_None
        };
        if (keypadKey != ImGuiKey.ImGuiKey_None)
        {
            return keypadKey;
        }

        // What the key types, so that shortcuts such as Ctrl+Z are right for every keyboard layout
        var namedKey = key switch
        {
            >= KeyboardKey.A and <= KeyboardKey.Z => ImGuiKey.ImGuiKey_A + (int)(key - KeyboardKey.A),
            >= KeyboardKey.Number0 and <= KeyboardKey.Number9 => ImGuiKey.ImGuiKey_0 + (int)(key - KeyboardKey.Number0),
            >= KeyboardKey.F1 and <= KeyboardKey.F12 => ImGuiKey.ImGuiKey_F1 + (int)(key - KeyboardKey.F1),
            >= KeyboardKey.F13 and <= KeyboardKey.F24 => ImGuiKey.ImGuiKey_F13 + (int)(key - KeyboardKey.F13),
            KeyboardKey.Tab => ImGuiKey.ImGuiKey_Tab,
            KeyboardKey.Left => ImGuiKey.ImGuiKey_LeftArrow,
            KeyboardKey.Right => ImGuiKey.ImGuiKey_RightArrow,
            KeyboardKey.Up => ImGuiKey.ImGuiKey_UpArrow,
            KeyboardKey.Down => ImGuiKey.ImGuiKey_DownArrow,
            KeyboardKey.PageUp => ImGuiKey.ImGuiKey_PageUp,
            KeyboardKey.PageDown => ImGuiKey.ImGuiKey_PageDown,
            KeyboardKey.Home => ImGuiKey.ImGuiKey_Home,
            KeyboardKey.End => ImGuiKey.ImGuiKey_End,
            KeyboardKey.Insert => ImGuiKey.ImGuiKey_Insert,
            KeyboardKey.Delete => ImGuiKey.ImGuiKey_Delete,
            KeyboardKey.Backspace => ImGuiKey.ImGuiKey_Backspace,
            KeyboardKey.Space => ImGuiKey.ImGuiKey_Space,
            KeyboardKey.Return => ImGuiKey.ImGuiKey_Enter,
            KeyboardKey.Escape => ImGuiKey.ImGuiKey_Escape,
            KeyboardKey.Comma => ImGuiKey.ImGuiKey_Comma,
            KeyboardKey.Period => ImGuiKey.ImGuiKey_Period,
            KeyboardKey.SemiColon => ImGuiKey.ImGuiKey_Semicolon,
            KeyboardKey.CapsLock => ImGuiKey.ImGuiKey_CapsLock,
            KeyboardKey.ScrollLock => ImGuiKey.ImGuiKey_ScrollLock,
            KeyboardKey.NumLockClear => ImGuiKey.ImGuiKey_NumLock,
            KeyboardKey.PrintScreen => ImGuiKey.ImGuiKey_PrintScreen,
            KeyboardKey.Pause => ImGuiKey.ImGuiKey_Pause,
            KeyboardKey.Application => ImGuiKey.ImGuiKey_Menu,
            _ => ImGuiKey.ImGuiKey_None
        };
        if (namedKey != ImGuiKey.ImGuiKey_None)
        {
            return namedKey;
        }

        // Where the key is again, for keys that type something else in other layouts
        return scancode switch
        {
            SDL_Scancode.SDL_SCANCODE_LCTRL => ImGuiKey.ImGuiKey_LeftCtrl,
            SDL_Scancode.SDL_SCANCODE_LSHIFT => ImGuiKey.ImGuiKey_LeftShift,
            SDL_Scancode.SDL_SCANCODE_LALT => ImGuiKey.ImGuiKey_LeftAlt,
            SDL_Scancode.SDL_SCANCODE_LGUI => ImGuiKey.ImGuiKey_LeftSuper,
            SDL_Scancode.SDL_SCANCODE_RCTRL => ImGuiKey.ImGuiKey_RightCtrl,
            SDL_Scancode.SDL_SCANCODE_RSHIFT => ImGuiKey.ImGuiKey_RightShift,
            SDL_Scancode.SDL_SCANCODE_RALT => ImGuiKey.ImGuiKey_RightAlt,
            SDL_Scancode.SDL_SCANCODE_RGUI => ImGuiKey.ImGuiKey_RightSuper,
            SDL_Scancode.SDL_SCANCODE_GRAVE => ImGuiKey.ImGuiKey_GraveAccent,
            SDL_Scancode.SDL_SCANCODE_MINUS => ImGuiKey.ImGuiKey_Minus,
            SDL_Scancode.SDL_SCANCODE_EQUALS => ImGuiKey.ImGuiKey_Equal,
            SDL_Scancode.SDL_SCANCODE_LEFTBRACKET => ImGuiKey.ImGuiKey_LeftBracket,
            SDL_Scancode.SDL_SCANCODE_RIGHTBRACKET => ImGuiKey.ImGuiKey_RightBracket,
            SDL_Scancode.SDL_SCANCODE_BACKSLASH => ImGuiKey.ImGuiKey_Backslash,
            SDL_Scancode.SDL_SCANCODE_NONUSBACKSLASH => ImGuiKey.ImGuiKey_Oem102,
            SDL_Scancode.SDL_SCANCODE_SEMICOLON => ImGuiKey.ImGuiKey_Semicolon,
            SDL_Scancode.SDL_SCANCODE_APOSTROPHE => ImGuiKey.ImGuiKey_Apostrophe,
            SDL_Scancode.SDL_SCANCODE_COMMA => ImGuiKey.ImGuiKey_Comma,
            SDL_Scancode.SDL_SCANCODE_PERIOD => ImGuiKey.ImGuiKey_Period,
            SDL_Scancode.SDL_SCANCODE_SLASH => ImGuiKey.ImGuiKey_Slash,
            _ => ImGuiKey.ImGuiKey_None
        };
    }
}
