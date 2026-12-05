// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using static bottlenoselabs.ImGui.Interop;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.ImGui.Tests;

public sealed class ImGuiKeysTests
{
    [Theory]
    [InlineData(KeyboardKey.A, SDL_Scancode.SDL_SCANCODE_A, ImGuiKey.ImGuiKey_A)]
    [InlineData(KeyboardKey.Z, SDL_Scancode.SDL_SCANCODE_Z, ImGuiKey.ImGuiKey_Z)]
    [InlineData(KeyboardKey.Number0, SDL_Scancode.SDL_SCANCODE_0, ImGuiKey.ImGuiKey_0)]
    [InlineData(KeyboardKey.Number9, SDL_Scancode.SDL_SCANCODE_9, ImGuiKey.ImGuiKey_9)]
    [InlineData(KeyboardKey.F1, SDL_Scancode.SDL_SCANCODE_F1, ImGuiKey.ImGuiKey_F1)]
    [InlineData(KeyboardKey.F12, SDL_Scancode.SDL_SCANCODE_F12, ImGuiKey.ImGuiKey_F12)]
    [InlineData(KeyboardKey.F24, SDL_Scancode.SDL_SCANCODE_F24, ImGuiKey.ImGuiKey_F24)]
    [InlineData(KeyboardKey.Return, SDL_Scancode.SDL_SCANCODE_RETURN, ImGuiKey.ImGuiKey_Enter)]
    [InlineData(KeyboardKey.Minus, SDL_Scancode.SDL_SCANCODE_MINUS, ImGuiKey.ImGuiKey_Minus)]
    [InlineData(KeyboardKey.LeftControl, SDL_Scancode.SDL_SCANCODE_LCTRL, ImGuiKey.ImGuiKey_LeftCtrl)]
    public void KeysAreTheSame(
        KeyboardKey key,
        SDL_Scancode scancode,
        ImGuiKey expected)
    {
        Assert.Equal(expected, ImGuiKeys.Get(key, scancode));
    }

    [Fact]
    public void LettersAreWhatTheKeyTypesInTheKeyboardLayout()
    {
        // On a French keyboard, the key where Q is on an American one types A
        Assert.Equal(ImGuiKey.ImGuiKey_A, ImGuiKeys.Get(KeyboardKey.A, SDL_Scancode.SDL_SCANCODE_Q));
    }

    [Theory]
    [InlineData(SDL_Scancode.SDL_SCANCODE_KP_0, ImGuiKey.ImGuiKey_Keypad0)]
    [InlineData(SDL_Scancode.SDL_SCANCODE_KP_1, ImGuiKey.ImGuiKey_Keypad1)]
    [InlineData(SDL_Scancode.SDL_SCANCODE_KP_9, ImGuiKey.ImGuiKey_Keypad9)]
    public void KeypadKeysStayKeypadKeysWithoutNumLock(SDL_Scancode scancode, ImGuiKey expected)
    {
        Assert.Equal(expected, ImGuiKeys.Get(KeyboardKey.Home, scancode));
    }

    [Fact]
    public void AnUnknownKeyIsNone()
    {
        Assert.Equal(ImGuiKey.ImGuiKey_None, ImGuiKeys.Get(KeyboardKey.VolumeUp, SDL_Scancode.SDL_SCANCODE_VOLUMEUP));
    }
}
