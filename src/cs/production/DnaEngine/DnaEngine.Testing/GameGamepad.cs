// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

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

    public void Press(GamepadButton button)
    {
        ButtonDown(button);
        _driver.Step();
        ButtonUp(button);
        _driver.Step();
    }

    public void ButtonDown(GamepadButton button)
    {
        SetButton(button, isDown: true);
    }

    public void ButtonUp(GamepadButton button)
    {
        SetButton(button, isDown: false);
    }

    public void MoveLeftStick(float x, float y)
    {
        SetAxis(GamepadAxis.LeftX, ToAxisValue(x));
        SetAxis(GamepadAxis.LeftY, ToAxisValue(y));
    }

    public void MoveRightStick(float x, float y)
    {
        SetAxis(GamepadAxis.RightX, ToAxisValue(x));
        SetAxis(GamepadAxis.RightY, ToAxisValue(y));
    }

    public void PullLeftTrigger(float amount)
    {
        SetAxis(GamepadAxis.LeftTrigger, ToTriggerValue(amount));
    }

    public void PullRightTrigger(float amount)
    {
        SetAxis(GamepadAxis.RightTrigger, ToTriggerValue(amount));
    }

    public GameRumble GetRumble()
    {
        GameRumble rumble = default;
        _driver.Send(
            TestCommand.GetRumble,
            writer => writer.Write(_id),
            reader => rumble = new GameRumble(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
        return rumble;
    }

    public void Disconnect()
    {
        _driver.SendInput(TestCommand.DisconnectJoystick, _id, static _ => { });
    }

    internal static short ToAxisValue(float value)
    {
        return (short)MathF.Round(Math.Clamp(value, -1, 1) * short.MaxValue);
    }

    internal static short ToTriggerValue(float amount)
    {
        return (short)MathF.Round(short.MinValue + (Math.Clamp(amount, 0, 1) * ushort.MaxValue));
    }

    private void SetButton(GamepadButton button, bool isDown)
    {
        _driver.SendInput(
            TestCommand.JoystickButton,
            _id,
            writer =>
            {
                writer.Write((int)button);
                writer.Write(isDown);
            });
    }

    private void SetAxis(GamepadAxis axis, short value)
    {
        _driver.SendInput(
            TestCommand.JoystickAxis,
            _id,
            writer =>
            {
                writer.Write((int)axis);
                writer.Write(value);
            });
    }
}
