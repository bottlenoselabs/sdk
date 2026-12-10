// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public abstract unsafe partial class Application
{
    private readonly List<Joystick> _joysticks = [];
    private readonly List<Gamepad> _gamepads = [];

    private readonly HashSet<KeyboardButton> _pressedButtons = [];
    private Cursor? _cursor;

    public Cursor? Cursor
    {
        get => _cursor is { IsDisposed: false } ? _cursor : null;
        set
        {
            if (Checks.IsEnabled && value is { IsDisposed: true })
            {
                Checks.Fail("Application.Cursor can't be a cursor that was disposed.");
                return;
            }

            if (!SDL_SetCursor(value == null ? SDL_GetDefaultCursor() : value.HandleTyped))
            {
                Error.NativeFunctionFailed(nameof(SDL_SetCursor));
            }

            _cursor = value;
        }
    }

    public IReadOnlyList<Joystick> Joysticks => _joysticks;

    public IReadOnlyList<Gamepad> Gamepads => _gamepads;

    protected virtual void OnMouseConnected(int mouseId)
    {
    }

    protected virtual void OnMouseDisconnected(int mouseId)
    {
    }

    protected virtual void OnKeyboardConnected(int keyboardId)
    {
    }

    protected virtual void OnKeyboardDisconnected(int keyboardId)
    {
    }

    protected virtual void OnFileDropped(in FileDropEvent e)
    {
    }

    protected virtual void OnJoystickConnected(Joystick joystick)
    {
    }

    protected virtual void OnJoystickDisconnected(Joystick joystick)
    {
    }

    protected virtual void OnJoystickButtonDown(in JoystickButtonEvent e)
    {
    }

    protected virtual void OnJoystickButtonUp(in JoystickButtonEvent e)
    {
    }

    protected virtual void OnJoystickAxisMove(in JoystickAxisEvent e)
    {
    }

    protected virtual void OnJoystickHatMove(in JoystickHatEvent e)
    {
    }

    protected virtual void OnJoystickBallMove(in JoystickBallEvent e)
    {
    }

    protected virtual void OnJoystickBatteryChanged(in JoystickBatteryEvent e)
    {
    }

    protected virtual void OnGamepadConnected(Gamepad gamepad)
    {
    }

    protected virtual void OnGamepadDisconnected(Gamepad gamepad)
    {
    }

    protected virtual void OnGamepadButtonDown(in GamepadButtonEvent e)
    {
    }

    protected virtual void OnGamepadButtonUp(in GamepadButtonEvent e)
    {
    }

    protected virtual void OnGamepadAxisMove(in GamepadAxisEvent e)
    {
    }

    protected virtual void OnPenMove(in PenMoveEvent e)
    {
    }

    protected virtual void OnPenAxisChanged(in PenAxisEvent e)
    {
    }

    protected virtual void OnTextInput(in TextInputEvent e)
    {
    }

    protected virtual void OnTouchDown(in TouchEvent e)
    {
    }

    protected virtual void OnTouchMove(in TouchEvent e)
    {
    }

    protected virtual void OnTouchUp(in TouchEvent e)
    {
    }

    internal bool IsButtonDown(KeyboardButton button)
    {
        return _pressedButtons.Contains(button);
    }

    private void HandleFileDropEvent(in SDL_DropEvent e)
    {
        var window = WindowsById.GetValueOrDefault((int)e.windowID.Data)!;
        OnFileDropped(new FileDropEvent(window, CString.ToString(e.data), new Vector2(e.x, e.y)));
    }

    private void HandleTextInputEvent(in SDL_TextInputEvent e)
    {
        var window = WindowsById.GetValueOrDefault((int)e.windowID.Data)!;
        OnTextInput(new TextInputEvent(window, CString.ToString(e.text)));
    }

    private void HandleTouchEvent(in SDL_TouchFingerEvent e, SDL_TouchDeviceType deviceType)
    {
        var isTrackpad = deviceType is
            SDL_TouchDeviceType.SDL_TOUCH_DEVICE_INDIRECT_ABSOLUTE or
            SDL_TouchDeviceType.SDL_TOUCH_DEVICE_INDIRECT_RELATIVE;

        if (isTrackpad || !WindowsById.TryGetValue((int)e.windowID.Data, out var window))
        {
            return;
        }

        var windowSize = new Vector2(window.Size.Width, window.Size.Height);
        var touchEvent = new TouchEvent(
            window,
            unchecked((long)e.fingerID.Data),
            new Vector2(e.x, e.y) * windowSize,
            new Vector2(e.dx, e.dy) * windowSize,
            e.pressure,
            e.type == SDL_EventType.SDL_EVENT_FINGER_CANCELED);
        switch (e.type)
        {
            case SDL_EventType.SDL_EVENT_FINGER_DOWN:
                OnTouchDown(touchEvent);
                break;
            case SDL_EventType.SDL_EVENT_FINGER_MOTION:
                OnTouchMove(touchEvent);
                break;
            default:
                OnTouchUp(touchEvent);
                break;
        }
    }

    private void HandleJoystickEvent(in SDL_Event e)
    {
        var eventType = (SDL_EventType)e.type;
        if (eventType == SDL_EventType.SDL_EVENT_JOYSTICK_ADDED)
        {
            ConnectJoystick(e.jdevice.which);
            return;
        }

        var joystick = FindJoystick(e.jdevice.which);
        if (joystick == null)
        {
            return;
        }

        switch (eventType)
        {
            case SDL_EventType.SDL_EVENT_JOYSTICK_REMOVED:
                _joysticks.Remove(joystick);
                joystick.Dispose();
                OnJoystickDisconnected(joystick);
                break;
            case SDL_EventType.SDL_EVENT_JOYSTICK_BUTTON_DOWN:
                OnJoystickButtonDown(new JoystickButtonEvent(joystick, e.jbutton.button, isDown: true));
                break;
            case SDL_EventType.SDL_EVENT_JOYSTICK_BUTTON_UP:
                OnJoystickButtonUp(new JoystickButtonEvent(joystick, e.jbutton.button, isDown: false));
                break;
            case SDL_EventType.SDL_EVENT_JOYSTICK_AXIS_MOTION:
                OnJoystickAxisMove(new JoystickAxisEvent(joystick, e.jaxis.axis, e.jaxis.value));
                break;
            case SDL_EventType.SDL_EVENT_JOYSTICK_HAT_MOTION:
                OnJoystickHatMove(new JoystickHatEvent(joystick, e.jhat.hat, (JoystickHat)e.jhat.value));
                break;
            case SDL_EventType.SDL_EVENT_JOYSTICK_BALL_MOTION:
                OnJoystickBallMove(new JoystickBallEvent(joystick, e.jball.ball, new Vector2(e.jball.xrel, e.jball.yrel)));
                break;
            case SDL_EventType.SDL_EVENT_JOYSTICK_BATTERY_UPDATED:
                OnJoystickBatteryChanged(new JoystickBatteryEvent(joystick, ToPowerState(e.jbattery.state), ToPercent(e.jbattery.percent)));
                break;
        }
    }

    private void HandleGamepadEvent(in SDL_Event e)
    {
        var eventType = (SDL_EventType)e.type;
        if (eventType == SDL_EventType.SDL_EVENT_GAMEPAD_ADDED)
        {
            ConnectGamepad(e.gdevice.which);
            return;
        }

        var gamepad = FindGamepad(e.gdevice.which);
        if (gamepad == null)
        {
            return;
        }

        switch (eventType)
        {
            case SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED:
                _gamepads.Remove(gamepad);
                gamepad.Dispose();
                OnGamepadDisconnected(gamepad);
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN:
                OnGamepadButtonDown(new GamepadButtonEvent(gamepad, (GamepadButton)e.gbutton.button, isDown: true));
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP:
                OnGamepadButtonUp(new GamepadButtonEvent(gamepad, (GamepadButton)e.gbutton.button, isDown: false));
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION:
                OnGamepadAxisMove(new GamepadAxisEvent(gamepad, (GamepadAxis)e.gaxis.axis, e.gaxis.value));
                break;
        }
    }

    private void HandlePenMotionEvent(in SDL_PenMotionEvent e)
    {
        var window = WindowsById.GetValueOrDefault((int)e.windowID.Data)!;
        var isDown = (e.pen_state.Data & SDL_PEN_INPUT_DOWN) != 0;
        OnPenMove(new PenMoveEvent(window, (int)e.which.Data, new Vector2(e.x, e.y), isDown));
    }

    private void HandlePenAxisEvent(in SDL_PenAxisEvent e)
    {
        var window = WindowsById.GetValueOrDefault((int)e.windowID.Data)!;
        OnPenAxisChanged(new PenAxisEvent(window, (int)e.which.Data, (PenAxis)e.axis, e.value));
    }

    private void ConnectJoystick(SDL_JoystickID id)
    {
        var handle = SDL_OpenJoystick(id);
        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_OpenJoystick));
            return;
        }

        var joystick = new Joystick(handle);
        _joysticks.Add(joystick);
        OnJoystickConnected(joystick);
    }

    private void ConnectGamepad(SDL_JoystickID id)
    {
        var handle = SDL_OpenGamepad(id);
        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_OpenGamepad));
            return;
        }

        var gamepad = new Gamepad(handle);
        _gamepads.Add(gamepad);
        OnGamepadConnected(gamepad);
    }

    private void DisconnectAll()
    {
        foreach (var gamepad in _gamepads)
        {
            gamepad.Dispose();
        }

        foreach (var joystick in _joysticks)
        {
            joystick.Dispose();
        }

        _gamepads.Clear();
        _joysticks.Clear();
    }

    private Joystick? FindJoystick(SDL_JoystickID id)
    {
        foreach (var joystick in _joysticks)
        {
            if (joystick.Id == (int)id.Data)
            {
                return joystick;
            }
        }

        return null;
    }

    private Gamepad? FindGamepad(SDL_JoystickID id)
    {
        foreach (var gamepad in _gamepads)
        {
            if (gamepad.Id == (int)id.Data)
            {
                return gamepad;
            }
        }

        return null;
    }

    private static PowerState ToPowerState(SDL_PowerState state)
    {
        return state == SDL_PowerState.SDL_POWERSTATE_ERROR ? PowerState.Unknown : (PowerState)state;
    }

    private static int? ToPercent(int percent)
    {
        return percent < 0 ? null : percent;
    }
}
