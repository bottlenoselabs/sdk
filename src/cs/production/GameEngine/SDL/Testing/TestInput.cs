// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL;

/// <summary>
///     Puts a test's input in SDL's queue as the events that a real keyboard, mouse or touch screen would cause. It doesn't move the
///     computer's own mouse. Gamepads are SDL's virtual ones, which a game uses like any other.
/// </summary>
internal sealed unsafe class TestInput : IDisposable
{
    private const ulong TouchDeviceId = 1;

    private readonly Dictionary<uint, IntPtr> _gamepads = [];
    private readonly Dictionary<int, Vector2> _fingers = [];
    private readonly List<IntPtr> _texts = [];
    private uint _mouseButtons;
    private int? _mouseFinger;

    public Vector2 MousePosition { get; private set; }

    public void Dispose()
    {
        foreach (var gamepad in _gamepads.Keys.ToArray())
        {
            DisconnectGamepad(gamepad);
        }

        FreeTexts();
    }

    /// <summary>
    ///     Frees the text of events. Call it when the game has handled them.
    /// </summary>
    public void FreeTexts()
    {
        foreach (var text in _texts)
        {
            Marshal.FreeCoTaskMem(text);
        }

        _texts.Clear();
    }

    public static void Resize(
        Window window,
        int width,
        int height)
    {
        // The window system changes the size, and SDL then sends the events
        if (!SDL_SetWindowSize(window.HandleTyped, width, height))
        {
            throw new InvalidOperationException($"The window can't be resized: {Error.GetMessage()}");
        }

        _ = SDL_SyncWindow(window.HandleTyped);
    }

    public static void Close(Window window)
    {
        var e = default(SDL_Event);
        e.window.type = SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED;
        e.window.windowID = SDL_GetWindowID(window.HandleTyped);
        Push(ref e);

        // As SDL does when someone closes the last one
        if (Application.WindowsById.Count == 1)
        {
            e = default;
            e.quit.type = SDL_EventType.SDL_EVENT_QUIT;
            Push(ref e);
        }
    }

    public static void SetKey(
        Window window,
        uint key,
        bool isDown,
        bool isRepeat)
    {
        uint modifiers = SDL_GetModState().Data;
        var modifier = GetModifier(key);
        modifiers = isDown ? modifiers | modifier : modifiers & ~modifier;
        var sdlModifiers = default(SDL_Keymod);
        sdlModifiers.Data = (ushort)modifiers;
        SDL_SetModState(sdlModifiers);

        var e = default(SDL_Event);
        e.key.type = isDown ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP;
        e.key.windowID = SDL_GetWindowID(window.HandleTyped);
        e.key.key.Data = key;
        e.key.scancode = SDL_GetScancodeFromKey(e.key.key, null);
        e.key.mod = sdlModifiers;
        e.key.down = isDown;
        e.key.repeat = isRepeat;
        Push(ref e);
    }

    public void EnterText(Window window, string text)
    {
        if (!SDL_TextInputActive(window.HandleTyped))
        {
            throw new InvalidOperationException(
                "The game isn't taking text now, so a keyboard wouldn't send it any. Click its text field first, and step a few frames.");
        }

        // The event only points to it
        var textPointer = Marshal.StringToCoTaskMemUTF8(text);
        _texts.Add(textPointer);

        var e = default(SDL_Event);
        e.text.type = SDL_EventType.SDL_EVENT_TEXT_INPUT;
        e.text.windowID = SDL_GetWindowID(window.HandleTyped);
        e.text.text = new CString((byte*)textPointer);
        Push(ref e);
    }

    public void MoveMouse(
        Window window,
        Vector2 position,
        bool isTouch = false)
    {
        var e = default(SDL_Event);
        e.motion.type = SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        e.motion.windowID = SDL_GetWindowID(window.HandleTyped);
        e.motion.which = isTouch ? SDL_TOUCH_MOUSEID : default;
        e.motion.state.Data = _mouseButtons;
        e.motion.x = position.X;
        e.motion.y = position.Y;
        e.motion.xrel = position.X - MousePosition.X;
        e.motion.yrel = position.Y - MousePosition.Y;
        MousePosition = position;
        Push(ref e);
    }

    public void SetMouseButton(
        Window window,
        MouseButton button,
        bool isDown,
        byte clicks,
        bool isTouch = false)
    {
        // SDL's numbers are the same as MouseButton's
        var mask = 1u << ((int)button - 1);
        _mouseButtons = isDown ? _mouseButtons | mask : _mouseButtons & ~mask;

        var e = default(SDL_Event);
        e.button.type = isDown ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP;
        e.button.windowID = SDL_GetWindowID(window.HandleTyped);
        e.button.which = isTouch ? SDL_TOUCH_MOUSEID : default;
        e.button.button = (byte)button;
        e.button.down = isDown;
        e.button.clicks = clicks;
        e.button.x = MousePosition.X;
        e.button.y = MousePosition.Y;
        Push(ref e);
    }

    public void TurnMouseWheel(Window window, Vector2 amount)
    {
        var e = default(SDL_Event);
        e.wheel.type = SDL_EventType.SDL_EVENT_MOUSE_WHEEL;
        e.wheel.windowID = SDL_GetWindowID(window.HandleTyped);
        e.wheel.x = amount.X;
        e.wheel.y = amount.Y;
        e.wheel.integer_x = (int)amount.X;
        e.wheel.integer_y = (int)amount.Y;
        e.wheel.mouse_x = MousePosition.X;
        e.wheel.mouse_y = MousePosition.Y;
        Push(ref e);
    }

    public void Touch(
        Window window,
        int finger,
        TestTouchPhase phase,
        Vector2 position)
    {
        var isKnown = _fingers.TryGetValue(finger, out var previousPosition);
        if (isKnown == (phase == TestTouchPhase.Down))
        {
            throw new InvalidOperationException(isKnown ? $"Finger {finger} is already down." : $"Finger {finger} isn't down.");
        }

        TouchAsMouse(window, finger, phase, position);

        // SDL's fingers have positions from 0 to 1
        var size = new Vector2(Math.Max(window.Size.Width, 1), Math.Max(window.Size.Height, 1));
        var moved = isKnown ? position - previousPosition : Vector2.Zero;
        var e = default(SDL_Event);
        e.tfinger.type = phase switch
        {
            TestTouchPhase.Down => SDL_EventType.SDL_EVENT_FINGER_DOWN,
            TestTouchPhase.Move => SDL_EventType.SDL_EVENT_FINGER_MOTION,
            _ => SDL_EventType.SDL_EVENT_FINGER_UP
        };
        e.tfinger.windowID = SDL_GetWindowID(window.HandleTyped);
        e.tfinger.touchID.Data = TouchDeviceId;
        // 0 isn't a finger in SDL
        e.tfinger.fingerID.Data = (ulong)finger + 1;
        e.tfinger.x = position.X / size.X;
        e.tfinger.y = position.Y / size.Y;
        e.tfinger.dx = moved.X / size.X;
        e.tfinger.dy = moved.Y / size.Y;
        e.tfinger.pressure = phase == TestTouchPhase.Up ? 0 : 1;
        Push(ref e);

        if (phase == TestTouchPhase.Up)
        {
            _fingers.Remove(finger);
        }
        else
        {
            _fingers[finger] = position;
        }
    }

    public uint ConnectGamepad()
    {
        var description = default(SDL_VirtualJoystickDesc);
        description.version = (uint)sizeof(SDL_VirtualJoystickDesc);
        description.type = (ushort)SDL_JoystickType.SDL_JOYSTICK_TYPE_GAMEPAD;
        description.naxes = (ushort)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_COUNT;
        description.nbuttons = (ushort)SDL_GamepadButton.SDL_GAMEPAD_BUTTON_COUNT;
        description.name = (CString)"Test gamepad"u8;

        var id = SDL_AttachVirtualJoystick(&description);
        // Setting its buttons needs it open, also when the game doesn't open it
        var joystick = id.Data == 0 ? null : SDL_OpenJoystick(id);
        if (joystick == null)
        {
            throw new InvalidOperationException($"The gamepad can't be connected: {Error.GetMessage()}");
        }

        _gamepads.Add(id.Data, (IntPtr)joystick);
        return id.Data;
    }

    public void DisconnectGamepad(uint gamepad)
    {
        SDL_CloseJoystick(GetJoystick(gamepad));
        _gamepads.Remove(gamepad);
        _ = SDL_DetachVirtualJoystick(new SDL_JoystickID { Data = gamepad });
    }

    public void SetGamepadButton(
        uint gamepad,
        int button,
        bool isDown)
    {
        if (!SDL_SetJoystickVirtualButton(GetJoystick(gamepad), button, isDown))
        {
            throw new InvalidOperationException($"The gamepad's button can't be set: {Error.GetMessage()}");
        }
    }

    public void SetGamepadAxis(
        uint gamepad,
        int axis,
        short value)
    {
        if (!SDL_SetJoystickVirtualAxis(GetJoystick(gamepad), axis, value))
        {
            throw new InvalidOperationException($"The gamepad's axis can't be set: {Error.GetMessage()}");
        }
    }

    // SDL makes the first finger a mouse too, unless the game turns that off, but not for events that are pushed
    private void TouchAsMouse(
        Window window,
        int finger,
        TestTouchPhase phase,
        Vector2 position)
    {
        if (phase == TestTouchPhase.Down && _mouseFinger == null && SDL_GetHintBoolean(SDL_HINT_TOUCH_MOUSE_EVENTS, true))
        {
            _mouseFinger = finger;
            MoveMouse(window, position, isTouch: true);
            SetMouseButton(window, MouseButton.Left, isDown: true, clicks: 1, isTouch: true);
        }
        else if (_mouseFinger == finger)
        {
            MoveMouse(window, position, isTouch: true);
            if (phase == TestTouchPhase.Up)
            {
                SetMouseButton(window, MouseButton.Left, isDown: false, clicks: 1, isTouch: true);
                _mouseFinger = null;
            }
        }
    }

    private SDL_Joystick* GetJoystick(uint gamepad)
    {
        return _gamepads.TryGetValue(gamepad, out var joystick)
            ? (SDL_Joystick*)joystick
            : throw new InvalidOperationException("The gamepad isn't connected.");
    }

    private static uint GetModifier(uint key)
    {
        return key switch
        {
            0x400000e0u => SDL_KMOD_LCTRL,
            0x400000e1u => SDL_KMOD_LSHIFT,
            0x400000e2u => SDL_KMOD_LALT,
            0x400000e3u => SDL_KMOD_LGUI,
            0x400000e4u => SDL_KMOD_RCTRL,
            0x400000e5u => SDL_KMOD_RSHIFT,
            0x400000e6u => SDL_KMOD_RALT,
            0x400000e7u => SDL_KMOD_RGUI,
            _ => 0
        };
    }

    private static void Push(ref SDL_Event e)
    {
        // Copied into the queue. SDL sets the time
        fixed (SDL_Event* pointer = &e)
        {
            if (!SDL_PushEvent(pointer))
            {
                throw new InvalidOperationException($"SDL didn't take the event: {Error.GetMessage()}");
            }
        }
    }
}
