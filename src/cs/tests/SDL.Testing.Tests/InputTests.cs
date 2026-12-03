// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.SDL.Testing.Tests;

public sealed class InputTests : IDisposable
{
    private readonly GameDriver _game = Games.StartTestGame();

    public InputTests()
    {
        // Without what happens as the window opens
        _game.Step();
        _game.SendCommand("events");
    }

    public void Dispose()
    {
        _game.Dispose();
    }

    [Fact]
    public void KeysArriveInOrder()
    {
        _game.KeyDown(KeyboardKey.A);
        _game.KeyDown(KeyboardKey.A, isRepeat: true);
        _game.KeyDown(KeyboardKey.Left);
        _game.KeyUp(KeyboardKey.A);
        AssertEvents();
        _game.Step();
        AssertEvents("key down A", "key down A repeat", "key down Left", "key up A");
    }

    [Fact]
    public void PressedKeysHaveModifiers()
    {
        _game.Press(KeyboardKey.LeftControl, KeyboardKey.S);
        AssertEvents(
            "key down LeftControl",
            "control and SDL_SCANCODE_LCTRL",
            "key down S",
            "control and SDL_SCANCODE_S",
            "key up S",
            "key up LeftControl");

        _game.Press(KeyboardKey.S);
        AssertEvents("key down S", "key up S");
    }

    [Fact]
    public void TextNeedsATextField()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => _game.TypeText("Hello"));
        Assert.Contains("isn't taking text", exception.Message, StringComparison.Ordinal);

        _game.SendCommand("start text");
        _game.TypeText("Héllo 👋");
        AssertEvents("text Héllo 👋");
    }

    [Fact]
    public void ClicksAreWhereTheMouseIs()
    {
        _game.MoveMouse(10, 10);
        _game.Click(30, 50, MouseButton.Right, clickCount: 2);
        AssertEvents(
            "mouse move 10,10 by 10,10",
            "mouse move 30,50 by 20,40",
            "mouse down Right 30,50",
            "mouse up Right 30,50",
            "mouse down Right 30,50",
            "click 2",
            "mouse up Right 30,50");
    }

    [Fact]
    public void DraggingMovesWithTheButtonDown()
    {
        _game.Drag(new Vector2(10, 20), new Vector2(30, 20), frameCount: 2);
        AssertEvents(
            "mouse move 10,20 by 10,20",
            "mouse down Left 10,20",
            "mouse move 20,20 by 10,0",
            "mouse move 30,20 by 10,0",
            "mouse up Left 30,20");
    }

    [Fact]
    public void TheWheelTurnsWhereTheMouseIs()
    {
        _game.MoveMouse(5, 5);
        _game.MoveMouseBy(2, -1);
        _game.Scroll(-1.5f);
        AssertEvents("mouse move 5,5 by 5,5", "mouse move 7,4 by 2,-1", "wheel 0,-1.5 at 7,4");
    }

    [Fact]
    public void TheFirstFingerIsAMouseToo()
    {
        _game.TouchDown(0, 160, 100);
        _game.TouchDown(1, 80, 50);
        _game.TouchMove(1, 160, 50);
        _game.TouchUp(0, 160, 100);
        _game.TouchUp(1, 160, 50);
        _game.Step();
        AssertEvents(
            "mouse move 160,100 by 160,100",
            "mouse down Left 160,100",
            "finger 1 down 0.5,0.5",
            "finger 2 down 0.25,0.25",
            "finger 2 move 0.5,0.25",
            "mouse move 160,100 by 0,0",
            "mouse up Left 160,100",
            "finger 1 up 0.5,0.5",
            "finger 2 up 0.5,0.25");
    }

    [Fact]
    public void AFingerHasToBeDownToMove()
    {
        Assert.Throws<InvalidOperationException>(() => _game.TouchMove(0, 1, 1));
        _game.TouchDown(0, 1, 1);
        Assert.Throws<InvalidOperationException>(() => _game.TouchDown(0, 1, 1));
    }

    [Fact]
    public void GamepadsAreLikeRealOnes()
    {
        var gamepad = _game.ConnectGamepad();
        _game.Step(2);
        AssertEvents("gamepad added True");

        // SDL first says where all of them are
        gamepad.MoveLeftStick(0.1f, 0.1f);
        _game.Step();
        _game.SendCommand("events");

        gamepad.Press(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH);
        gamepad.MoveLeftStick(-1, 0.5f);
        gamepad.PullRightTrigger(1);
        _game.Step();
        AssertEvents(
            "gamepad SDL_GAMEPAD_BUTTON_SOUTH down",
            "gamepad SDL_GAMEPAD_BUTTON_SOUTH up",
            "gamepad SDL_GAMEPAD_AXIS_LEFTX -32767",
            "gamepad SDL_GAMEPAD_AXIS_LEFTY 16384",
            "gamepad SDL_GAMEPAD_AXIS_RIGHT_TRIGGER 32767");

        gamepad.Disconnect();
        _game.Step();
        Assert.Contains("gamepad removed", _game.SendCommand("events"), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => gamepad.ButtonDown(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH));
    }

    private void AssertEvents(params string[] expected)
    {
        Assert.Equal(string.Join('\n', expected), _game.SendCommand("events"));
    }
}
