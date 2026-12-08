// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

// Several mice and keyboards, dropped files, joysticks, gamepads and pens
public abstract unsafe partial class Application
{
    private readonly List<Joystick> _joysticks = [];
    private readonly List<Gamepad> _gamepads = [];

    // From the events, and not from SDL, so that a test's keys are in it too
    private readonly HashSet<KeyboardButton> _pressedButtons = [];
    private Cursor? _cursor;

    /// <summary>
    ///     Gets or sets the mouse's cursor in the application's windows, or <c>null</c> for the operating system's usual one. The
    ///     application doesn't own it: dispose of it after it's not the cursor anymore, or when the application exits. It's hidden in
    ///     <see cref="Window.IsRelativeMouseMode">relative mouse mode</see>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The cursor is disposed.</exception>
    public Cursor? Cursor
    {
        get => _cursor is { IsDisposed: false } ? _cursor : null;
        set
        {
            if (value != null)
            {
                ObjectDisposedException.ThrowIf(value.IsDisposed, value);
            }

            if (!SDL_SetCursor(value == null ? SDL_GetDefaultCursor() : value.HandleTyped))
            {
                Error.NativeFunctionFailed(nameof(SDL_SetCursor));
            }

            _cursor = value;
        }
    }

    /// <summary>
    ///     Gets the joysticks that are connected, the first one first. Gamepads are in it too. It's empty until <see cref="OnStart" /> is done.
    /// </summary>
    public IReadOnlyList<Joystick> Joysticks => _joysticks;

    /// <summary>
    ///     Gets the gamepads that are connected, the first one first. It's empty until <see cref="OnStart" /> is done.
    /// </summary>
    public IReadOnlyList<Gamepad> Gamepads => _gamepads;

    /// <summary>
    ///     Called when a mouse is connected, and for those that already are when the application starts.
    /// </summary>
    /// <param name="mouseId">Its ID, as in <see cref="MouseMoveEvent.MouseId" />.</param>
    protected virtual void OnMouseConnected(int mouseId)
    {
    }

    /// <summary>
    ///     Called when a mouse is disconnected.
    /// </summary>
    /// <param name="mouseId">Its ID, as in <see cref="MouseMoveEvent.MouseId" />.</param>
    protected virtual void OnMouseDisconnected(int mouseId)
    {
    }

    /// <summary>
    ///     Called when a keyboard is connected, and for those that already are when the application starts.
    /// </summary>
    /// <param name="keyboardId">Its ID, as in <see cref="KeyboardEvent.KeyboardId" />.</param>
    protected virtual void OnKeyboardConnected(int keyboardId)
    {
    }

    /// <summary>
    ///     Called when a keyboard is disconnected.
    /// </summary>
    /// <param name="keyboardId">Its ID, as in <see cref="KeyboardEvent.KeyboardId" />.</param>
    protected virtual void OnKeyboardDisconnected(int keyboardId)
    {
    }

    /// <summary>
    ///     Called when a file or a folder is dropped on a window, once for each if there are several.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnFileDropped(in FileDropEvent e)
    {
    }

    /// <summary>
    ///     Called when a joystick is connected, and for each one that already is when the application starts.
    /// </summary>
    /// <param name="joystick">The joystick, which is in <see cref="Joysticks" /> now.</param>
    protected virtual void OnJoystickConnected(Joystick joystick)
    {
    }

    /// <summary>
    ///     Called when a joystick is disconnected. Its <see cref="Joystick.Id" /> and <see cref="Joystick.Name" /> are still there.
    /// </summary>
    /// <param name="joystick">The joystick, which isn't in <see cref="Joysticks" /> anymore.</param>
    protected virtual void OnJoystickDisconnected(Joystick joystick)
    {
    }

    /// <summary>
    ///     Called when a button of a joystick is pressed down.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnJoystickButtonDown(in JoystickButtonEvent e)
    {
    }

    /// <summary>
    ///     Called when a button of a joystick is released.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnJoystickButtonUp(in JoystickButtonEvent e)
    {
    }

    /// <summary>
    ///     Called when an axis of a joystick moves.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnJoystickAxisMove(in JoystickAxisEvent e)
    {
    }

    /// <summary>
    ///     Called when a hat of a joystick is pressed in another direction, or released.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnJoystickHatMove(in JoystickHatEvent e)
    {
    }

    /// <summary>
    ///     Called when a ball of a joystick is turned.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnJoystickBallMove(in JoystickBallEvent e)
    {
    }

    /// <summary>
    ///     Called when the battery of a joystick or a gamepad changes.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnJoystickBatteryChanged(in JoystickBatteryEvent e)
    {
    }

    /// <summary>
    ///     Called when a gamepad is connected, and for each one that already is when the application starts.
    /// </summary>
    /// <param name="gamepad">The gamepad, which is in <see cref="Gamepads" /> now.</param>
    protected virtual void OnGamepadConnected(Gamepad gamepad)
    {
    }

    /// <summary>
    ///     Called when a gamepad is disconnected. Its <see cref="Gamepad.Id" /> and <see cref="Gamepad.Name" /> are still there.
    /// </summary>
    /// <param name="gamepad">The gamepad, which isn't in <see cref="Gamepads" /> anymore.</param>
    protected virtual void OnGamepadDisconnected(Gamepad gamepad)
    {
    }

    /// <summary>
    ///     Called when a button of a gamepad is pressed down.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnGamepadButtonDown(in GamepadButtonEvent e)
    {
    }

    /// <summary>
    ///     Called when a button of a gamepad is released.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnGamepadButtonUp(in GamepadButtonEvent e)
    {
    }

    /// <summary>
    ///     Called when a stick or a trigger of a gamepad moves.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnGamepadAxisMove(in GamepadAxisEvent e)
    {
    }

    /// <summary>
    ///     Called when a pen moves, over the surface or on it.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnPenMove(in PenMoveEvent e)
    {
    }

    /// <summary>
    ///     Called when the pressure, the tilt, or something else that a pen measures changes.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnPenAxisChanged(in PenAxisEvent e)
    {
    }

    /// <summary>
    ///     Called when someone enters text, after <see cref="Window.TryStartTextInput" />. Unlike <see cref="OnKeyDown" />, it has what the keys
    ///     write together, also for languages with more characters than keys. Keys that don't write, such as backspace and return, only come to
    ///     <see cref="OnKeyDown" />.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnTextInput(in TextInputEvent e)
    {
    }

    /// <summary>
    ///     Called when a finger touches a touch screen. The first finger is a mouse too, so <see cref="OnMouseDown" /> is called as well, with -1
    ///     as the ID of the mouse.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnTouchDown(in TouchEvent e)
    {
    }

    /// <summary>
    ///     Called when a finger moves on a touch screen.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnTouchMove(in TouchEvent e)
    {
    }

    /// <summary>
    ///     Called when a finger is lifted from a touch screen, or when the system took the touch away: see <see cref="TouchEvent.IsCanceled" />.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnTouchUp(in TouchEvent e)
    {
    }

    internal bool IsButtonDown(KeyboardButton button)
    {
        return _pressedButtons.Contains(button);
    }

    private void HandleFileDropEvent(in SDL_DropEvent e)
    {
        // NOTE: Without a window, it must be created outside of managed C# code.
        var window = WindowsById.GetValueOrDefault((int)e.windowID.Data)!;
        OnFileDropped(new FileDropEvent(window, CString.ToString(e.data), new Vector2(e.x, e.y)));
    }

    private void HandleTextInputEvent(in SDL_TextInputEvent e)
    {
        // NOTE: Without a window, it must be created outside of managed C# code.
        var window = WindowsById.GetValueOrDefault((int)e.windowID.Data)!;
        OnTextInput(new TextInputEvent(window, CString.ToString(e.text)));
    }

    private void HandleTouchEvent(in SDL_TouchFingerEvent e, SDL_TouchDeviceType deviceType)
    {
        // A trackpad's positions aren't in the window. Macs send them for each finger, also while it scrolls or moves the mouse
        var isTrackpad = deviceType is
            SDL_TouchDeviceType.SDL_TOUCH_DEVICE_INDIRECT_ABSOLUTE or
            SDL_TouchDeviceType.SDL_TOUCH_DEVICE_INDIRECT_RELATIVE;

        // Without its size, the position isn't known. The window can be gone by now
        if (isTrackpad || !WindowsById.TryGetValue((int)e.windowID.Data, out var window))
        {
            return;
        }

        // SDL's go from 0 to 1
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

        // The ID is at the same place in all of these events. It's unknown if the joystick couldn't be opened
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
        // NOTE: Without a window, it must be created outside of managed C# code.
        var window = WindowsById.GetValueOrDefault((int)e.windowID.Data)!;
        var isDown = (e.pen_state.Data & SDL_PEN_INPUT_DOWN) != 0;
        OnPenMove(new PenMoveEvent(window, (int)e.which.Data, new Vector2(e.x, e.y), isDown));
    }

    private void HandlePenAxisEvent(in SDL_PenAxisEvent e)
    {
        // NOTE: Without a window, it must be created outside of managed C# code.
        var window = WindowsById.GetValueOrDefault((int)e.windowID.Data)!;
        OnPenAxisChanged(new PenAxisEvent(window, (int)e.which.Data, (PenAxis)e.axis, e.value));
    }

    private void ConnectJoystick(SDL_JoystickID id)
    {
        // SDL only sends what happens on those that are open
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
