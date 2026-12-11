// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static unsafe class InputRecordingFormat
{
    public const int Version = 3;

    public const int OldestReplayableVersion = 1;

    public const int FirstVersionWithPlayersLanguages = 3;

    public const char LanguagesSeparator = ',';

    public const long MaximumJobsFinished = 1 << 20;

    public const string Extension = ".dnainput";

    public const long MaximumSize = 64 * 1024 * 1024;

    public static readonly TimeSpan MaximumTime = TimeSpan.FromMinutes(15);

    public static ReadOnlySpan<byte> Magic => "DNAINPUT"u8;

    public static int GetEventSize(SDL_EventType type)
    {
        return type switch
        {
            SDL_EventType.SDL_EVENT_QUIT => sizeof(SDL_QuitEvent),
            SDL_EventType.SDL_EVENT_LOCALE_CHANGED => sizeof(SDL_CommonEvent),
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

internal enum InputRecordKind : byte
{
    Event = 1,

    Frame = 2,

    Window = 3,

    MousePosition = 4,

    ClipboardText = 5,

    End = 6,

    StartCommand = 7,

    JobsFinished = 8,

    PlayersLanguages = 9
}

internal enum InputRecordingEnd : byte
{
    Exited = 1,

    TimeLimit = 2,

    SizeLimit = 3
}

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
