// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     What a recording of input has: <see cref="Magic" />, <see cref="Version" /> (int), the seed of <see cref="Application.Random" /> (long),
///     when it started (long UTC ticks), what ran and where (int length, UTF-8), and then records that each start with an
///     <see cref="InputRecordKind" />. Numbers are little-endian, as on every platform that the engine runs on, and events are SDL's own structs,
///     which stay the same in SDL 3.
/// </summary>
internal static unsafe class InputRecordingFormat
{
    /// <summary>
    ///     Changes with every change to what a recording has.
    /// </summary>
    public const int Version = 2;

    public const int OldestReplayableVersion = 1;

    public const long MaximumJobsFinished = 1 << 20;

    /// <summary>
    ///     The extension of a recording's file, which is next to the log file of the same run.
    /// </summary>
    public const string Extension = ".dnainput";

    /// <summary>
    ///     How large a recording can get, also with input that comes faster than usual. It stops after the frame that reaches it.
    /// </summary>
    public const long MaximumSize = 64 * 1024 * 1024;

    /// <summary>
    ///     How much of the application's time a recording has, so that it doesn't fill the player's disk. It stops after the frame that reaches
    ///     it.
    /// </summary>
    public static readonly TimeSpan MaximumTime = TimeSpan.FromMinutes(15);

    /// <summary>
    ///     Gets what a recording starts with.
    /// </summary>
    public static ReadOnlySpan<byte> Magic => "DNAINPUT"u8;

    /// <summary>
    ///     Gets the size of an event's own struct, which is what a recording has of it.
    /// </summary>
    /// <param name="type">The event's type.</param>
    /// <returns>The size in bytes, or 0 if events of the type aren't recorded.</returns>
    public static int GetEventSize(SDL_EventType type)
    {
        return type switch
        {
            SDL_EventType.SDL_EVENT_QUIT => sizeof(SDL_QuitEvent),
            SDL_EventType.SDL_EVENT_WINDOW_RESIZED or
                SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED or
                SDL_EventType.SDL_EVENT_WINDOW_MAXIMIZED or
                SDL_EventType.SDL_EVENT_WINDOW_RESTORED or
                SDL_EventType.SDL_EVENT_WINDOW_MOUSE_ENTER or
                SDL_EventType.SDL_EVENT_WINDOW_MOUSE_LEAVE or
                SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED or
                SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST or
                SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED => sizeof(SDL_WindowEvent),
            SDL_EventType.SDL_EVENT_KEY_DOWN or SDL_EventType.SDL_EVENT_KEY_UP => sizeof(SDL_KeyboardEvent),
            SDL_EventType.SDL_EVENT_TEXT_EDITING => sizeof(SDL_TextEditingEvent),
            SDL_EventType.SDL_EVENT_TEXT_INPUT => sizeof(SDL_TextInputEvent),
            SDL_EventType.SDL_EVENT_KEYBOARD_ADDED or SDL_EventType.SDL_EVENT_KEYBOARD_REMOVED => sizeof(SDL_KeyboardDeviceEvent),
            SDL_EventType.SDL_EVENT_MOUSE_MOTION => sizeof(SDL_MouseMotionEvent),
            SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP => sizeof(SDL_MouseButtonEvent),
            SDL_EventType.SDL_EVENT_MOUSE_WHEEL => sizeof(SDL_MouseWheelEvent),
            SDL_EventType.SDL_EVENT_MOUSE_ADDED or SDL_EventType.SDL_EVENT_MOUSE_REMOVED => sizeof(SDL_MouseDeviceEvent),
            SDL_EventType.SDL_EVENT_JOYSTICK_AXIS_MOTION => sizeof(SDL_JoyAxisEvent),
            SDL_EventType.SDL_EVENT_JOYSTICK_BALL_MOTION => sizeof(SDL_JoyBallEvent),
            SDL_EventType.SDL_EVENT_JOYSTICK_HAT_MOTION => sizeof(SDL_JoyHatEvent),
            SDL_EventType.SDL_EVENT_JOYSTICK_BUTTON_DOWN or SDL_EventType.SDL_EVENT_JOYSTICK_BUTTON_UP => sizeof(SDL_JoyButtonEvent),
            SDL_EventType.SDL_EVENT_JOYSTICK_ADDED or
                SDL_EventType.SDL_EVENT_JOYSTICK_REMOVED or
                SDL_EventType.SDL_EVENT_JOYSTICK_UPDATE_COMPLETE => sizeof(SDL_JoyDeviceEvent),
            SDL_EventType.SDL_EVENT_JOYSTICK_BATTERY_UPDATED => sizeof(SDL_JoyBatteryEvent),
            SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION => sizeof(SDL_GamepadAxisEvent),
            SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN or SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP => sizeof(SDL_GamepadButtonEvent),
            SDL_EventType.SDL_EVENT_GAMEPAD_ADDED or
                SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED or
                SDL_EventType.SDL_EVENT_GAMEPAD_REMAPPED or
                SDL_EventType.SDL_EVENT_GAMEPAD_UPDATE_COMPLETE or
                SDL_EventType.SDL_EVENT_GAMEPAD_STEAM_HANDLE_UPDATED => sizeof(SDL_GamepadDeviceEvent),
            SDL_EventType.SDL_EVENT_GAMEPAD_TOUCHPAD_DOWN or
                SDL_EventType.SDL_EVENT_GAMEPAD_TOUCHPAD_MOTION or
                SDL_EventType.SDL_EVENT_GAMEPAD_TOUCHPAD_UP => sizeof(SDL_GamepadTouchpadEvent),
            SDL_EventType.SDL_EVENT_GAMEPAD_SENSOR_UPDATE => sizeof(SDL_GamepadSensorEvent),
            SDL_EventType.SDL_EVENT_FINGER_DOWN or
                SDL_EventType.SDL_EVENT_FINGER_UP or
                SDL_EventType.SDL_EVENT_FINGER_MOTION or
                SDL_EventType.SDL_EVENT_FINGER_CANCELED => sizeof(SDL_TouchFingerEvent),
            SDL_EventType.SDL_EVENT_PINCH_BEGIN or
                SDL_EventType.SDL_EVENT_PINCH_UPDATE or
                SDL_EventType.SDL_EVENT_PINCH_END => sizeof(SDL_PinchFingerEvent),
            SDL_EventType.SDL_EVENT_PEN_PROXIMITY_IN or SDL_EventType.SDL_EVENT_PEN_PROXIMITY_OUT => sizeof(SDL_PenProximityEvent),
            SDL_EventType.SDL_EVENT_PEN_DOWN or SDL_EventType.SDL_EVENT_PEN_UP => sizeof(SDL_PenTouchEvent),
            SDL_EventType.SDL_EVENT_PEN_BUTTON_DOWN or SDL_EventType.SDL_EVENT_PEN_BUTTON_UP => sizeof(SDL_PenButtonEvent),
            SDL_EventType.SDL_EVENT_PEN_MOTION => sizeof(SDL_PenMotionEvent),
            SDL_EventType.SDL_EVENT_PEN_AXIS => sizeof(SDL_PenAxisEvent),
            _ => 0
        };
    }

    /// <summary>
    ///     Gets whether events of a type are of whoever plays: what a replay has instead of the input of the computer that it runs on. Dropped
    ///     files and the suggestions for text aren't recorded, as they point to what's only on the player's computer.
    /// </summary>
    /// <param name="type">The event's type.</param>
    /// <returns><c>true</c> if they're of whoever plays; otherwise, <c>false</c>.</returns>
    public static bool IsOfPlayer(SDL_EventType type)
    {
        return GetEventSize(type) != 0 || type is
            SDL_EventType.SDL_EVENT_TEXT_EDITING_CANDIDATES or
            SDL_EventType.SDL_EVENT_DROP_FILE or
            SDL_EventType.SDL_EVENT_DROP_TEXT or
            SDL_EventType.SDL_EVENT_DROP_BEGIN or
            SDL_EventType.SDL_EVENT_DROP_COMPLETE or
            SDL_EventType.SDL_EVENT_DROP_POSITION;
    }
}

/// <summary>
///     What a record of an input recording is. See <see cref="InputRecordingFormat" />.
/// </summary>
internal enum InputRecordKind : byte
{
    /// <summary>
    ///     An event, as big as <see cref="InputRecordingFormat.GetEventSize" /> says, and then what it points to: the text of text events
    ///     (int length, UTF-8, 0), whose pointer in the event is 0, a joystick that's connected (see <see cref="InputRecordingJoystick" />), and
    ///     the device of touch events (int).
    /// </summary>
    Event = 1,

    /// <summary>
    ///     The application's time of a frame (long ticks), after its events and before its update.
    /// </summary>
    Frame = 2,

    /// <summary>
    ///     A window that the application created (uint SDL window ID), so that a replay knows which of its own windows that is.
    /// </summary>
    Window = 3,

    /// <summary>
    ///     Where the mouse was when the application asked (2 floats), with <see cref="DnaEngine.Window.GetMousePosition" />.
    /// </summary>
    MousePosition = 4,

    /// <summary>
    ///     The clipboard's text when the application asked (int length, UTF-8), with <see cref="Clipboard.GetText" />.
    /// </summary>
    ClipboardText = 5,

    /// <summary>
    ///     The end, and why (<see cref="InputRecordingEnd" />). A recording without it ended with its application, such as in a crash.
    /// </summary>
    End = 6,

    /// <summary>
    ///     A command that the application ran when it started (int length, UTF-8), from <see cref="ApplicationOptions.StartCommands" />, before
    ///     its first frame: a replay runs these instead of its own.
    /// </summary>
    StartCommand = 7,

    JobsFinished = 8
}

/// <summary>
///     Why a recording of input ended.
/// </summary>
internal enum InputRecordingEnd : byte
{
    /// <summary>
    ///     The application exited.
    /// </summary>
    Exited = 1,

    /// <summary>
    ///     It reached <see cref="InputRecordingFormat.MaximumTime" />.
    /// </summary>
    TimeLimit = 2,

    /// <summary>
    ///     It reached <see cref="InputRecordingFormat.MaximumSize" />.
    /// </summary>
    SizeLimit = 3
}

/// <summary>
///     What a recording has of a joystick or a gamepad that's connected, so that a replay can connect one like it: whether it's a gamepad
///     (byte), its <c>SDL_JoystickType</c> (ushort), vendor and product (2 ushorts), counts of axes, buttons, hats and balls (4 ints), whether
///     it can rumble and rumble its triggers (2 bytes), and its name (int length, UTF-8, 0).
/// </summary>
internal readonly record struct InputRecordingJoystick(
    bool IsGamepad,
    SDL_JoystickType Type,
    ushort Vendor,
    ushort Product,
    int AxesCount,
    int ButtonsCount,
    int HatsCount,
    int BallsCount,
    bool CanRumble,
    bool CanRumbleTriggers);
