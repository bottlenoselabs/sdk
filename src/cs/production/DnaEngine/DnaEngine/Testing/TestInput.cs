// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Puts a test's input in SDL's queue as the events that a real keyboard, mouse or touch screen would cause. It doesn't move the
///     computer's own mouse. Joysticks and gamepads are SDL's virtual ones, which a game uses like any other.
/// </summary>
internal sealed unsafe class TestInput : IDisposable
{
    private const ulong TouchDeviceId = 1;
    private const uint PenId = 1;

    private readonly Dictionary<uint, IntPtr> _joysticks = [];
    private readonly Dictionary<uint, IntPtr> _rumbles = [];
    private readonly Dictionary<int, Vector2> _fingers = [];
    private readonly List<IntPtr> _texts = [];
    private uint _mouseButtons;
    private int? _mouseFinger;
    private Vector2 _penPosition;
    private uint _penState = SDL_PEN_INPUT_IN_PROXIMITY;

    public Vector2 MousePosition { get; private set; }

    public void Dispose()
    {
        foreach (var joystick in _joysticks.Keys.ToArray())
        {
            DisconnectJoystick(joystick);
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
        uint keyboard,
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
        e.key.which.Data = keyboard;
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

        var e = default(SDL_Event);
        e.text.type = SDL_EventType.SDL_EVENT_TEXT_INPUT;
        e.text.windowID = SDL_GetWindowID(window.HandleTyped);
        e.text.text = Allocate(text);
        Push(ref e);
    }

    public void MoveMouse(
        Window window,
        Vector2 position,
        uint mouse = 0)
    {
        var e = default(SDL_Event);
        e.motion.type = SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        e.motion.windowID = SDL_GetWindowID(window.HandleTyped);
        e.motion.which.Data = mouse;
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
        uint mouse = 0)
    {
        // SDL's numbers are the same as MouseButton's
        var mask = 1u << ((int)button - 1);
        _mouseButtons = isDown ? _mouseButtons | mask : _mouseButtons & ~mask;

        var e = default(SDL_Event);
        e.button.type = isDown ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP;
        e.button.windowID = SDL_GetWindowID(window.HandleTyped);
        e.button.which.Data = mouse;
        e.button.button = (byte)button;
        e.button.down = isDown;
        e.button.clicks = clicks;
        e.button.x = MousePosition.X;
        e.button.y = MousePosition.Y;
        Push(ref e);
    }

    public void TurnMouseWheel(
        Window window,
        uint mouse,
        Vector2 amount)
    {
        var e = default(SDL_Event);
        e.wheel.type = SDL_EventType.SDL_EVENT_MOUSE_WHEEL;
        e.wheel.windowID = SDL_GetWindowID(window.HandleTyped);
        e.wheel.which.Data = mouse;
        e.wheel.x = amount.X;
        e.wheel.y = amount.Y;
        e.wheel.integer_x = (int)amount.X;
        e.wheel.integer_y = (int)amount.Y;
        e.wheel.mouse_x = MousePosition.X;
        e.wheel.mouse_y = MousePosition.Y;
        Push(ref e);
    }

    public static void SetMouseConnected(uint mouse, bool isConnected)
    {
        var e = default(SDL_Event);
        e.mdevice.type = isConnected ? SDL_EventType.SDL_EVENT_MOUSE_ADDED : SDL_EventType.SDL_EVENT_MOUSE_REMOVED;
        e.mdevice.which.Data = mouse;
        Push(ref e);
    }

    public static void SetKeyboardConnected(uint keyboard, bool isConnected)
    {
        var e = default(SDL_Event);
        e.kdevice.type = isConnected ? SDL_EventType.SDL_EVENT_KEYBOARD_ADDED : SDL_EventType.SDL_EVENT_KEYBOARD_REMOVED;
        e.kdevice.which.Data = keyboard;
        Push(ref e);
    }

    public void DropFile(
        Window window,
        Vector2 position,
        string path)
    {
        var e = default(SDL_Event);
        e.drop.type = SDL_EventType.SDL_EVENT_DROP_FILE;
        e.drop.windowID = SDL_GetWindowID(window.HandleTyped);
        e.drop.x = position.X;
        e.drop.y = position.Y;
        e.drop.data = Allocate(path);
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

        var isLifted = phase is TestTouchPhase.Up or TestTouchPhase.Cancel;
        TouchAsMouse(window, finger, phase, position);

        // SDL's fingers have positions from 0 to 1
        var size = new Vector2(Math.Max(window.Size.Width, 1), Math.Max(window.Size.Height, 1));
        var moved = isKnown ? position - previousPosition : Vector2.Zero;
        var e = default(SDL_Event);
        e.tfinger.type = phase switch
        {
            TestTouchPhase.Down => SDL_EventType.SDL_EVENT_FINGER_DOWN,
            TestTouchPhase.Move => SDL_EventType.SDL_EVENT_FINGER_MOTION,
            TestTouchPhase.Cancel => SDL_EventType.SDL_EVENT_FINGER_CANCELED,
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
        e.tfinger.pressure = isLifted ? 0 : 1;
        Push(ref e);

        if (isLifted)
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
        description.type = (ushort)SDL_JoystickType.SDL_JOYSTICK_TYPE_GAMEPAD;
        description.naxes = (ushort)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_COUNT;
        description.nbuttons = (ushort)SDL_GamepadButton.SDL_GAMEPAD_BUTTON_COUNT;
        description.name = (CString)"Test gamepad"u8;

        var rumble = (TestRumble*)NativeMemory.AllocZeroed((nuint)sizeof(TestRumble));
        TestRumble.Connect(rumble, ref description);
        try
        {
            var id = Connect(description);
            _rumbles.Add(id, (IntPtr)rumble);
            return id;
        }
        catch (InvalidOperationException)
        {
            NativeMemory.Free(rumble);
            throw;
        }
    }

    public TestRumble GetRumble(uint gamepad)
    {
        return _rumbles.TryGetValue(gamepad, out var rumble)
            ? *(TestRumble*)rumble
            : throw new InvalidOperationException("It isn't connected.");
    }

    public uint ConnectJoystick(
        int axesCount,
        int buttonsCount,
        int hatsCount)
    {
        var description = default(SDL_VirtualJoystickDesc);
        description.type = (ushort)SDL_JoystickType.SDL_JOYSTICK_TYPE_FLIGHT_STICK;
        description.naxes = (ushort)axesCount;
        description.nbuttons = (ushort)buttonsCount;
        description.nhats = (ushort)hatsCount;
        description.name = (CString)"Test joystick"u8;
        return Connect(description);
    }

    public void DisconnectJoystick(uint joystick)
    {
        SDL_CloseJoystick(GetJoystick(joystick));
        _joysticks.Remove(joystick);
        _ = SDL_DetachVirtualJoystick(new SDL_JoystickID { Data = joystick });

        // SDL doesn't write to it anymore
        if (_rumbles.Remove(joystick, out var rumble))
        {
            NativeMemory.Free((void*)rumble);
        }
    }

    public void SetJoystickButton(
        uint joystick,
        int button,
        bool isDown)
    {
        Check(SDL_SetJoystickVirtualButton(GetJoystick(joystick), button, isDown), "button");
    }

    public void SetJoystickAxis(
        uint joystick,
        int axis,
        short value)
    {
        Check(SDL_SetJoystickVirtualAxis(GetJoystick(joystick), axis, value), "axis");
    }

    public void SetJoystickHat(
        uint joystick,
        int hat,
        JoystickHat value)
    {
        Check(SDL_SetJoystickVirtualHat(GetJoystick(joystick), hat, (byte)value), "hat");
    }

    public void MovePen(Window window, Vector2 position)
    {
        _penPosition = position;
        var e = default(SDL_Event);
        e.pmotion.type = SDL_EventType.SDL_EVENT_PEN_MOTION;
        e.pmotion.windowID = SDL_GetWindowID(window.HandleTyped);
        e.pmotion.which.Data = PenId;
        e.pmotion.pen_state.Data = _penState;
        e.pmotion.x = position.X;
        e.pmotion.y = position.Y;
        Push(ref e);
    }

    public void SetPenAxis(
        Window window,
        PenAxis axis,
        float value)
    {
        // A pen touches the surface when it's pressed
        if (axis == PenAxis.Pressure)
        {
            _penState = SDL_PEN_INPUT_IN_PROXIMITY | (value > 0 ? SDL_PEN_INPUT_DOWN : 0);
        }

        var e = default(SDL_Event);
        e.paxis.type = SDL_EventType.SDL_EVENT_PEN_AXIS;
        e.paxis.windowID = SDL_GetWindowID(window.HandleTyped);
        e.paxis.which.Data = PenId;
        e.paxis.pen_state.Data = _penState;
        e.paxis.x = _penPosition.X;
        e.paxis.y = _penPosition.Y;
        e.paxis.axis = (SDL_PenAxis)axis;
        e.paxis.value = value;
        Push(ref e);
    }

    // Events only point to their text
    private CString Allocate(string text)
    {
        var textPointer = Marshal.StringToCoTaskMemUTF8(text);
        _texts.Add(textPointer);
        return new CString((byte*)textPointer);
    }

    private uint Connect(SDL_VirtualJoystickDesc description)
    {
        description.version = (uint)sizeof(SDL_VirtualJoystickDesc);
        var id = SDL_AttachVirtualJoystick(&description);
        // Setting its buttons needs it open, also when the game doesn't open it
        var joystick = id.Data == 0 ? null : SDL_OpenJoystick(id);
        if (joystick == null)
        {
            throw new InvalidOperationException($"The {CString.ToString(description.name)} can't be connected: {Error.GetMessage()}");
        }

        _joysticks.Add(id.Data, (IntPtr)joystick);
        return id.Data;
    }

    private static void Check(bool isSuccess, string part)
    {
        if (!isSuccess)
        {
            throw new InvalidOperationException($"The {part} can't be set: {Error.GetMessage()}");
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
            MoveMouse(window, position, SDL_TOUCH_MOUSEID.Data);
            SetMouseButton(window, MouseButton.Left, isDown: true, clicks: 1, SDL_TOUCH_MOUSEID.Data);
        }
        else if (_mouseFinger == finger)
        {
            MoveMouse(window, position, SDL_TOUCH_MOUSEID.Data);
            if (phase is TestTouchPhase.Up or TestTouchPhase.Cancel)
            {
                SetMouseButton(window, MouseButton.Left, isDown: false, clicks: 1, SDL_TOUCH_MOUSEID.Data);
                _mouseFinger = null;
            }
        }
    }

    private SDL_Joystick* GetJoystick(uint id)
    {
        return _joysticks.TryGetValue(id, out var joystick)
            ? (SDL_Joystick*)joystick
            : throw new InvalidOperationException("It isn't connected.");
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

    public static void Push(ref SDL_Event e)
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
