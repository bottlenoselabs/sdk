// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

/// <summary>
///     A joystick that's connected to a game, from <see cref="GameDriver.ConnectJoystick" />. The game sees an ordinary one, which isn't a
///     gamepad.
/// </summary>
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

    /// <summary>
    ///     Holds a button down, from the next frame.
    /// </summary>
    /// <param name="button">The button's index.</param>
    public void ButtonDown(int button)
    {
        SetButton(button, isDown: true);
    }

    /// <summary>
    ///     Releases a button, from the next frame.
    /// </summary>
    /// <param name="button">The button's index.</param>
    public void ButtonUp(int button)
    {
        SetButton(button, isDown: false);
    }

    /// <summary>
    ///     Moves an axis, from the next frame. It stays there.
    /// </summary>
    /// <param name="axis">The axis's index.</param>
    /// <param name="value">From -1 to 1.</param>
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

    /// <summary>
    ///     Presses a hat, from the next frame. It stays there.
    /// </summary>
    /// <param name="hat">The hat's index.</param>
    /// <param name="value">The directions, or <see cref="JoystickHat.None" /> to release it.</param>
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

    /// <summary>
    ///     Disconnects the joystick, as if its cable was pulled out.
    /// </summary>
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
