// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.SDL.Testing;

/// <summary>
///     A gamepad that's connected to a game, from <see cref="GameDriver.ConnectGamepad" />. The game sees an ordinary one.
/// </summary>
[PublicAPI]
public sealed class GameGamepad
{
    private readonly GameDriver _driver;
    private readonly int _id;

    internal GameGamepad(GameDriver driver, int id)
    {
        _driver = driver;
        _id = id;
    }

    /// <summary>
    ///     Presses a button, and releases it a frame later. Steps 2 frames.
    /// </summary>
    /// <param name="button">The button.</param>
    public void Press(SDL_GamepadButton button)
    {
        ButtonDown(button);
        _driver.Step();
        ButtonUp(button);
        _driver.Step();
    }

    /// <summary>
    ///     Holds a button down, from the next frame.
    /// </summary>
    /// <param name="button">The button.</param>
    public void ButtonDown(SDL_GamepadButton button)
    {
        SetButton(button, isDown: true);
    }

    /// <summary>
    ///     Releases a button, from the next frame.
    /// </summary>
    /// <param name="button">The button.</param>
    public void ButtonUp(SDL_GamepadButton button)
    {
        SetButton(button, isDown: false);
    }

    /// <summary>
    ///     Moves the left stick, from the next frame. It stays there.
    /// </summary>
    /// <param name="x">From -1, left, to 1, right.</param>
    /// <param name="y">From -1, up, to 1, down.</param>
    public void MoveLeftStick(float x, float y)
    {
        SetAxis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, ToAxisValue(x));
        SetAxis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY, ToAxisValue(y));
    }

    /// <summary>
    ///     Moves the right stick, from the next frame. It stays there.
    /// </summary>
    /// <param name="x">From -1, left, to 1, right.</param>
    /// <param name="y">From -1, up, to 1, down.</param>
    public void MoveRightStick(float x, float y)
    {
        SetAxis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX, ToAxisValue(x));
        SetAxis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY, ToAxisValue(y));
    }

    /// <summary>
    ///     Pulls the left trigger, from the next frame. It stays there.
    /// </summary>
    /// <param name="amount">From 0, released, to 1.</param>
    public void PullLeftTrigger(float amount)
    {
        SetAxis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER, ToTriggerValue(amount));
    }

    /// <summary>
    ///     Pulls the right trigger, from the next frame. It stays there.
    /// </summary>
    /// <param name="amount">From 0, released, to 1.</param>
    public void PullRightTrigger(float amount)
    {
        SetAxis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER, ToTriggerValue(amount));
    }

    /// <summary>
    ///     Disconnects the gamepad, as if its cable was pulled out.
    /// </summary>
    public void Disconnect()
    {
        _driver.SendInput(TestCommand.DisconnectGamepad, _id, static _ => { });
    }

    internal static short ToAxisValue(float value)
    {
        return (short)MathF.Round(Math.Clamp(value, -1, 1) * short.MaxValue);
    }

    // A joystick's trigger goes through the axis's whole range. SDL makes a gamepad's, from 0 to the maximum, of it
    internal static short ToTriggerValue(float amount)
    {
        return (short)MathF.Round(short.MinValue + (Math.Clamp(amount, 0, 1) * ushort.MaxValue));
    }

    private void SetButton(SDL_GamepadButton button, bool isDown)
    {
        _driver.SendInput(
            TestCommand.GamepadButton,
            _id,
            writer =>
            {
                writer.Write((int)button);
                writer.Write(isDown);
            });
    }

    private void SetAxis(SDL_GamepadAxis axis, short value)
    {
        _driver.SendInput(
            TestCommand.GamepadAxis,
            _id,
            writer =>
            {
                writer.Write((int)axis);
                writer.Write(value);
            });
    }
}
