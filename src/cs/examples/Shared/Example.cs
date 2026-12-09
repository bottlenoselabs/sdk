// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples;

internal abstract class Example
{
    public const int Width = 640;

    public const int Height = 480;

    public TimeSpan Time { get; internal set; }

    public virtual Size StartWindowSize => new() { Width = Width, Height = Height };

    public virtual bool UsesNumberKeys => false;

    public virtual string Status => string.Empty;

    public virtual bool TryStart()
    {
        return true;
    }

    public virtual void OnStop()
    {
    }

    public virtual void OnKeyDown(in KeyboardEvent e)
    {
    }

    public virtual void OnKeyUp(in KeyboardEvent e)
    {
    }

    public virtual void OnKeyboardDisconnected(int keyboardId)
    {
    }

    public virtual void OnFileDropped(in FileDropEvent e)
    {
    }

    public virtual void OnMouseMove(in MouseMoveEvent e)
    {
    }

    public virtual void OnMouseDown(in MouseButtonEvent e)
    {
    }

    public virtual void OnMouseUp(in MouseButtonEvent e)
    {
    }

    public virtual void OnMouseDisconnected(int mouseId)
    {
    }

    public virtual void OnJoystickConnected(Joystick joystick)
    {
    }

    public virtual void OnJoystickDisconnected(Joystick joystick)
    {
    }

    public virtual void OnJoystickButtonDown(in JoystickButtonEvent e)
    {
    }

    public virtual void OnJoystickButtonUp(in JoystickButtonEvent e)
    {
    }

    public virtual void OnJoystickAxisMove(in JoystickAxisEvent e)
    {
    }

    public virtual void OnJoystickHatMove(in JoystickHatEvent e)
    {
    }

    public virtual void OnJoystickBallMove(in JoystickBallEvent e)
    {
    }

    public virtual void OnJoystickBatteryChanged(in JoystickBatteryEvent e)
    {
    }

    public virtual void OnGamepadConnected(Gamepad gamepad)
    {
    }

    public virtual void OnGamepadDisconnected(Gamepad gamepad)
    {
    }

    public virtual void OnGamepadButtonDown(in GamepadButtonEvent e)
    {
    }

    public virtual void OnGamepadButtonUp(in GamepadButtonEvent e)
    {
    }

    public virtual void OnGamepadAxisMove(in GamepadAxisEvent e)
    {
    }

    public virtual void OnPenMove(in PenMoveEvent e)
    {
    }

    public virtual void OnPenAxisChanged(in PenAxisEvent e)
    {
    }

    public virtual void OnCameraApproved(Camera camera)
    {
    }

    public virtual void OnCameraDenied(Camera camera)
    {
    }

    public virtual void OnUpdate(TimeSpan deltaTime)
    {
    }

    public abstract void OnDraw();
}
