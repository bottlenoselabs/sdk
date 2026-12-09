// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

[PublicAPI]
public sealed class GameJoystick
{
    private readonly GameDriver _driver;
    private readonly int _id;

    internal GameJoystick(GameDriver driver, int id)
    {
        _driver = driver;
        _id = id;
    }

    public void ButtonDown(int button)
    {
        SetButton(button, isDown: true);
    }

    public void ButtonUp(int button)
    {
        SetButton(button, isDown: false);
    }

    public void MoveAxis(int axis, float value)
    {
        _driver.SendInput(
            TestCommand.JoystickAxis,
            _id,
            writer =>
            {
                writer.Write(axis);
                writer.Write(GameGamepad.ToAxisValue(value));
            });
    }

    public void MoveHat(int hat, JoystickHat value)
    {
        _driver.SendInput(
            TestCommand.JoystickHat,
            _id,
            writer =>
            {
                writer.Write(hat);
                writer.Write((byte)value);
            });
    }

    public void Disconnect()
    {
        _driver.SendInput(TestCommand.DisconnectJoystick, _id, static _ => { });
    }

    private void SetButton(int button, bool isDown)
    {
        _driver.SendInput(
            TestCommand.JoystickButton,
            _id,
            writer =>
            {
                writer.Write(button);
                writer.Write(isDown);
            });
    }
}
