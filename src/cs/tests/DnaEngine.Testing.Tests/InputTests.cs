// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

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
    public void MiceAndKeyboardsCanBeToldApart()
    {
        var mouse = _game.ConnectMouse();
        var otherMouse = _game.ConnectMouse();
        var keyboard = _game.ConnectKeyboard();
        _game.Step();
        AssertEvents($"added mouse {mouse}", $"added mouse {otherMouse}", $"added keyboard {keyboard}");

        _game.MoveMouse(10, 10);
        _game.MouseId = mouse;
        _game.KeyboardId = keyboard;
        _game.Click(20, 10);
        _game.Press(KeyboardKey.Space);
        _game.MouseId = otherMouse;
        _game.KeyboardId = 0;
        _game.MoveMouseBy(1, 2);
        _game.Press(KeyboardKey.Space);
        AssertEvents(
            "mouse move 10,10 by 10,10",
            $"mouse move 20,10 by 10,0 mouse {mouse}",
            $"mouse down Left 20,10 mouse {mouse}",
            $"mouse up Left 20,10 mouse {mouse}",
            $"key down Space keyboard {keyboard}",
            $"key up Space keyboard {keyboard}",
            $"mouse move 21,12 by 1,2 mouse {otherMouse}",
            "key down Space",
            "key up Space");

        _game.DisconnectMouse(mouse);
        _game.DisconnectKeyboard(keyboard);
        _game.Step();
        AssertEvents($"removed mouse {mouse}", $"removed keyboard {keyboard}");
    }

    [Fact]
    public void ButtonsAreDownUntilTheyAreReleased()
    {
        Assert.Equal("false", _game.SendCommand("is-button-down", "Left"));
        _game.KeyDown(KeyboardKey.Left);
        Assert.Equal("false", _game.SendCommand("is-button-down", "Left"));
        _game.Step(2);
        Assert.Equal("true", _game.SendCommand("is-button-down", "Left"));
        Assert.Equal("false", _game.SendCommand("is-button-down", "Right"));
        _game.KeyDown(KeyboardKey.Left, isRepeat: true);
        _game.KeyUp(KeyboardKey.Left);
        _game.Step();
        Assert.Equal("false", _game.SendCommand("is-button-down", "Left"));
    }

    [Fact]
    public void ARelativeMouseIsOnlyTheGames()
    {
        Assert.Equal("True True", _game.SendCommand("relative-mouse", "on"));
        _game.MoveMouseBy(-50, 5000);
        _game.Step();
        AssertEvents("mouse move -50,5000 by -50,5000");
        Assert.Equal("True False", _game.SendCommand("relative-mouse", "off"));
    }

    [Fact]
    public void ACursorIsMadeFromImages()
    {
        Assert.Equal(
            ["hot spot outside False", "set True", "disposed True", "usual True"],
            _game.SendCommand("cursor").Split('\n'));
    }

    [Fact]
    public void FilesCanBeDropped()
    {
        _game.DropFile("Some folder/Größe.txt", 30, 40);
        AssertEvents($"dropped {Path.GetFullPath("Some folder/Größe.txt")} 30,40 True");
    }

    [Fact]
    public void ButtonsHaveKeys()
    {
        Assert.Equal("True Return None Return\nFalse Unknown None\nTrue A\nTrue\nFalse", _game.SendCommand("keyboard"));
        _game.Press(KeyboardKey.LeftShift, KeyboardKey.F1);
        AssertEvents(
            "key down LeftShift",
            "LeftShift with LeftShift",
            "key down F1",
            "F1 with LeftShift",
            "key up F1",
            "key up LeftShift");
    }

    [Fact]
    public void TheDisplayHasASize()
    {
        var size = _game.SendCommand("display").Split(' ').Select(int.Parse).ToArray();
        Assert.Equal(2, size.Length);
        Assert.All(size, length => Assert.InRange(length, 200, 20_000));
    }

    [Fact]
    public void CamerasAreOnlyTheTests()
    {
        Assert.Equal("no camera", _game.SendCommand("open-camera"));
        var camera = _game.ConnectCamera();
        const string Info = "CameraInfo { Id = 1, Name = Test camera, Position = Front }";
        Assert.Equal(Info, _game.SendCommand("open-camera"));
        _game.Step();
        AssertEvents();
        camera.Approve();
        _game.Step();
        AssertEvents("camera approved Approved True");

        // Open it again: the event is for the new one
        Assert.Equal(Info, _game.SendCommand("open-camera"));
        _game.Step();
        AssertEvents("camera approved Approved True");
        camera.Deny();
        _game.Step();
        AssertEvents("camera denied Denied True");

        Assert.Throws<ArgumentException>(() => camera.AddFrame(2, 2, new byte[15]));
    }

    [Fact]
    public void PressedKeysHaveModifiers()
    {
        _game.Press(KeyboardKey.LeftControl, KeyboardKey.S);
        AssertEvents(
            "key down LeftControl",
            "LeftControl with LeftControl",
            "key down S",
            "S with LeftControl",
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

        Assert.Equal("False True True", _game.SendCommand("start-text"));
        _game.TypeText("Héllo 👋");
        AssertEvents("text Héllo 👋 True");

        // Again, as when the cursor moves
        Assert.Equal("True True True", _game.SendCommand("start-text"));
        Assert.Equal("False", _game.SendCommand("stop-text"));
        Assert.Throws<InvalidOperationException>(() => _game.TypeText("Hello"));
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
        _game.MouseId = _game.ConnectMouse();
        _game.Scroll(0, 2);
        AssertEvents(
            "mouse move 5,5 by 5,5",
            "mouse move 7,4 by 2,-1",
            "wheel 0,-1.5 at 7,4",
            $"added mouse {_game.MouseId}",
            $"wheel 2,0 at 7,4 mouse {_game.MouseId}");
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
            "mouse move 160,100 by 160,100 mouse -1",
            "mouse down Left 160,100 mouse -1",
            "finger 1 160,100 1 down",
            "finger 2 80,50 1 down",
            "finger 2 160,50 1 move by 80,0",
            "mouse move 160,100 by 0,0 mouse -1",
            "mouse up Left 160,100 mouse -1",
            "finger 1 160,100 0 up",
            "finger 2 160,50 0 up");
    }

    [Fact]
    public void TheSystemCanTakeATouchAway()
    {
        _game.TouchDown(0, 10, 20);
        _game.TouchCancel(0, 10, 30);
        _game.Step();
        AssertEvents(
            "mouse move 10,20 by 10,20 mouse -1",
            "mouse down Left 10,20 mouse -1",
            "finger 1 10,20 1 down",
            "mouse move 10,30 by 0,10 mouse -1",
            "mouse up Left 10,30 mouse -1",
            "finger 1 10,30 0 up canceled");

        // It can touch the screen again
        _game.TouchDown(0, 10, 20);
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
        AssertEvents("gamepad added Test gamepad 1 1");

        // SDL first says where all of them are
        gamepad.MoveLeftStick(0.1f, 0.1f);
        _game.Step();
        _game.SendCommand("events");

        gamepad.Press(GamepadButton.South);
        gamepad.MoveLeftStick(-1, 0.5f);
        gamepad.PullRightTrigger(1);
        _game.Step();
        AssertEvents(
            "gamepad a South down True",
            "gamepad South up False",
            "gamepad leftx LeftX -1 -32767 -1",
            "gamepad lefty LeftY 0.5 16384 0.5",
            "gamepad righttrigger RightTrigger 1 32767 1");

        gamepad.Disconnect();
        _game.Step();
        Assert.Contains("gamepad removed Test gamepad 0,0 False 0", _game.SendCommand("events"), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => gamepad.ButtonDown(GamepadButton.South));
    }

    [Fact]
    public void GamepadsRumble()
    {
        var gamepad = _game.ConnectGamepad();
        _game.Step(2);
        Assert.Equal(default, gamepad.GetRumble());

        // Too much is as much as it can
        Assert.Equal("True True True", _game.SendCommand("rumble", "both", "1", "0.2", "60000"));
        Assert.Equal("True True True", _game.SendCommand("rumble", "triggers", "0.4", "2", "60000"));
        Assert.Equal(new GameRumble(1, 0.2f, 0.4f, 1), gamepad.GetRumble());

        Assert.Equal("True True True", _game.SendCommand("rumble", "triggers", "0", "0", "0"));
        Assert.Equal(new GameRumble(1, 0.2f, 0, 0), gamepad.GetRumble());

        // It ends by itself, also if it's shorter than SDL can have it
        Assert.Equal("True True True", _game.SendCommand("rumble", "both", "0.6", "0.6", "0.1"));
        Assert.Equal(new GameRumble(0.6f, 0.6f, 0, 0), gamepad.GetRumble());
        _game.WaitUntil(() => gamepad.GetRumble() == default, TimeSpan.FromSeconds(20));

        gamepad.Disconnect();
        _game.Step();
        Assert.Equal("False False False", _game.SendCommand("rumble", "both", "1", "1", "1000"));
        Assert.Throws<InvalidOperationException>(() => gamepad.GetRumble());
    }

    [Fact]
    public void JoysticksAreLikeRealOnes()
    {
        var joystick = _game.ConnectJoystick(2, 3, 1);
        _game.Step(2);
        AssertEvents("joystick added Test joystick 2 3 1");

        // SDL first says where an axis was
        joystick.MoveAxis(1, 0.1f);
        _game.Step();
        _game.SendCommand("events");

        joystick.ButtonDown(2);
        _game.Step();
        joystick.ButtonUp(2);
        joystick.MoveAxis(1, -1);
        joystick.MoveHat(0, JoystickHat.Up | JoystickHat.Right);
        _game.Step();
        var events = _game.SendCommand("events").Split('\n');
        string[] expected = ["joystick 2 down True", "joystick 2 up False", "joystick axis 1 -1 -32767 -1", "joystick hat 0 Up, Right Up, Right"];
        Assert.Equal(expected.Order(), events.Order());

        // SDL's joysticks for tests don't have these, so the game sends them to itself
        _game.SendCommand("ball-and-battery");
        _game.Step();
        AssertEvents("joystick ball 1 5,-7", "joystick battery Charging 80", "joystick battery Unknown unknown");

        joystick.Disconnect();
        _game.Step();
        Assert.Contains("joystick removed Test joystick 0 False 0", _game.SendCommand("events"), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => joystick.ButtonDown(0));
    }

    [Fact]
    public void APenIsDownWhenItsPressed()
    {
        _game.MovePen(10, 20);
        _game.SetPenAxis(PenAxis.Pressure, 0.5f);
        _game.MovePen(30, 40);
        _game.SetPenAxis(PenAxis.TiltX, -45);
        _game.SetPenAxis(PenAxis.Pressure, 0);
        _game.MovePen(50, 60);
        _game.Step();
        AssertEvents("pen move 10,20 False", "pen Pressure 0.5", "pen move 30,40 True", "pen TiltX -45", "pen Pressure 0", "pen move 50,60 False");
    }

    private void AssertEvents(params string[] expected)
    {
        Assert.Equal(string.Join('\n', expected), _game.SendCommand("events"));
    }
}
