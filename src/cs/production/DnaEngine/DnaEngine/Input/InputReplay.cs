// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Plays a recording of input back into its application: the recorded events in the frames that they were in, with the recorded times,
///     instead of the input of the computer that it runs on. See <see cref="InputRecorder" />.
/// </summary>
/// <remarks>
///     <para>
///         Joysticks and gamepads are SDL's virtual ones, which change before the frame's events, so that what the application asks SDL about
///         them is what it was in the recording. Windows are resized as they were. A frame of a replay makes no garbage.
///     </para>
/// </remarks>
internal sealed unsafe class InputReplay : IDisposable
{
    private readonly InputRecordingReader _reader;
    private readonly Dictionary<uint, uint> _windowIds = [];
    private readonly Dictionary<uint, VirtualJoystick> _joysticks = [];
    private int _position;
    private int _createdWindowCount;
    private Vector2 _mousePosition;
    private string _clipboardText = string.Empty;

    /// <summary>
    ///     Gets the recording.
    /// </summary>
    public InputRecordingReader Recording => _reader;

    /// <summary>
    ///     Gets the number of frames that were played.
    /// </summary>
    public int PlayedFrameCount { get; private set; }

    /// <summary>
    ///     Gets the application's time of the frames that were played.
    /// </summary>
    public TimeSpan PlayedTime { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether there's nothing more to play: neither a frame, nor events of a run that ended in the middle of one.
    /// </summary>
    public bool IsEnded { get; private set; }

    /// <summary>
    ///     Initializes a new instance of the <see cref="InputReplay" /> class.
    /// </summary>
    /// <param name="reader">The recording.</param>
    public InputReplay(InputRecordingReader reader)
    {
        _reader = reader;
        _position = reader.FirstRecord;
        IsEnded = !HasPlayableRecord(_position);
    }

    /// <summary>
    ///     Disconnects the joysticks and gamepads of the replay: the application gets their events in its next frame.
    /// </summary>
    public void Dispose()
    {
        foreach (var joystick in _joysticks.Values)
        {
            joystick.Disconnect();
        }

        _joysticks.Clear();
    }

    /// <summary>
    ///     Says that the application created a window, which is the one that the recorded run created at the same time.
    /// </summary>
    /// <param name="windowId">SDL's ID of the window.</param>
    public void OnWindowCreated(uint windowId)
    {
        var recordedIds = _reader.WindowIds;
        if (_createdWindowCount < recordedIds.Length)
        {
            _windowIds[recordedIds[_createdWindowCount]] = windowId;
        }

        _createdWindowCount++;
    }

    /// <summary>
    ///     Starts a frame: connects, moves and disconnects the replay's joysticks and gamepads, and resizes windows, as in the recording before the
    ///     frame's events. Then the application drops the events of the computer's own input, and takes the recorded ones.
    /// </summary>
    /// <param name="deltaTime">
    ///     The frame's time, or <c>null</c> if the recording ends with the events of a frame that its run didn't finish, such as because of an
    ///     exception.
    /// </param>
    /// <returns><c>true</c> if there's a frame to play; otherwise, <c>false</c> at the end.</returns>
    public bool TryBeginFrame(out TimeSpan? deltaTime)
    {
        deltaTime = null;
        SkipUntilPlayable();
        if (IsEnded)
        {
            return false;
        }

        var position = _position;
        while (_reader.TryRead(ref position, out var record) && record.Kind != InputRecordKind.End)
        {
            if (record.Kind == InputRecordKind.Frame)
            {
                deltaTime = record.DeltaTime;
                break;
            }

            if (record.Kind == InputRecordKind.Event)
            {
                Prepare(record);
            }
        }

        return true;
    }

    /// <summary>
    ///     Takes the frame's next event, as it is in this run: with its windows and joysticks, and pointing to its text in the recording.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <param name="touchDeviceType">The device of a touch event.</param>
    /// <returns><c>true</c> if there's one; otherwise, <c>false</c> after the frame's last one.</returns>
    public bool TryTakeEvent(out SDL_Event e, out SDL_TouchDeviceType touchDeviceType)
    {
        e = default;
        touchDeviceType = SDL_TouchDeviceType.SDL_TOUCH_DEVICE_INVALID;

        // What a handler of the event before didn't ask for, in this run
        SkipUntilPlayable();
        var position = _position;
        if (!_reader.TryRead(ref position, out var record) || record.Kind != InputRecordKind.Event)
        {
            return false;
        }

        _position = position;
        e = _reader.GetEvent(record);
        touchDeviceType = record.TouchDeviceType;
        MapWindow(ref e);
        if (IsJoystickEvent(record.EventType) && _joysticks.TryGetValue(e.jdevice.which.Data, out var joystick))
        {
            // At the same place in all joystick and gamepad events
            e.jdevice.which.Data = joystick.Id;
        }

        return true;
    }

    /// <summary>
    ///     Ends the frame's events. Then the application updates, and can take what it asked of the mouse and the clipboard in the recording.
    /// </summary>
    public void EndEvents()
    {
        SkipUntilPlayable();
        var position = _position;
        if (_reader.TryRead(ref position, out var record) && record.Kind == InputRecordKind.Frame)
        {
            _position = position;
            PlayedFrameCount++;
            PlayedTime += record.DeltaTime;
        }

        IsEnded = !HasPlayableRecord(_position);
    }

    /// <summary>
    ///     Gets where the mouse was when the recorded run asked at this time, or where it was the last time, if it didn't.
    /// </summary>
    /// <returns>The position.</returns>
    public Vector2 TakeMousePosition()
    {
        if (TryTake(InputRecordKind.MousePosition, out var record))
        {
            _mousePosition = record.MousePosition;
        }

        return _mousePosition;
    }

    /// <summary>
    ///     Gets the clipboard's text when the recorded run asked at this time, or what it was the last time, if it didn't.
    /// </summary>
    /// <returns>The text.</returns>
    public string TakeClipboardText()
    {
        if (TryTake(InputRecordKind.ClipboardText, out var record))
        {
            _clipboardText = _reader.GetText(record);
        }

        return _clipboardText;
    }

    public bool TryTakeJobsFinished(List<long> numbers, out long scheduledCount)
    {
        if (!TryTake(InputRecordKind.JobsFinished, out var record))
        {
            numbers.Clear();
            scheduledCount = 0;
            return false;
        }

        _reader.GetJobsFinished(record, numbers);
        scheduledCount = record.JobsScheduledCount;
        return true;
    }

    /// <summary>
    ///     Gets the value of a gamepad's joystick axis that SDL makes a gamepad axis's value of, for the replay's gamepads. A trigger goes through
    ///     the joystick axis's whole range, and SDL makes it from 0 to the maximum.
    /// </summary>
    /// <param name="axis">The gamepad axis.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The joystick axis's value.</returns>
    internal static short GetJoystickAxisValue(SDL_GamepadAxis axis, short value)
    {
        if (axis is not (SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER or SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER) || value < 0)
        {
            return value;
        }

        // About 2 joystick values make each trigger value. One of these, as SDL rounds with floats
        const double joystickValuesForEachTriggerValue = (double)(short.MaxValue - short.MinValue) / short.MaxValue;
        var estimate = (int)Math.Ceiling(value * joystickValuesForEachTriggerValue) + short.MinValue;
        for (var joystickValue = Math.Max(estimate - 1, short.MinValue); joystickValue <= Math.Min(estimate + 1, short.MaxValue); joystickValue++)
        {
            if (GetTriggerValue(joystickValue) == value)
            {
                return (short)joystickValue;
            }
        }

        return (short)Math.Clamp(estimate, short.MinValue, short.MaxValue);
    }

    /// <summary>
    ///     Gets the trigger's value that SDL makes of a gamepad's joystick axis, as SDL does it.
    /// </summary>
    /// <param name="joystickValue">The joystick axis's value.</param>
    /// <returns>The trigger's value.</returns>
    internal static int GetTriggerValue(int joystickValue)
    {
        var fraction = (float)(joystickValue - short.MinValue) / (short.MaxValue - short.MinValue);
        return (int)(fraction * short.MaxValue);
    }

    private static bool IsJoystickEvent(SDL_EventType type)
    {
        return type is >= SDL_EventType.SDL_EVENT_JOYSTICK_AXIS_MOTION and <= SDL_EventType.SDL_EVENT_GAMEPAD_STEAM_HANDLE_UPDATED;
    }

    // Before the frame's events, as SDL changes them before it sends their events
    private void Prepare(in InputRecord record)
    {
        var e = _reader.GetEvent(record);
        switch (record.EventType)
        {
            case SDL_EventType.SDL_EVENT_WINDOW_RESIZED:
                MapWindow(ref e);
                if (Application.WindowsById.TryGetValue((int)e.window.windowID.Data, out var window))
                {
                    _ = SDL_SetWindowSize(window.HandleTyped, e.window.data1, e.window.data2);
                    _ = SDL_SyncWindow(window.HandleTyped);
                }

                break;
            case SDL_EventType.SDL_EVENT_JOYSTICK_ADDED:
                if (!_joysticks.ContainsKey(e.jdevice.which.Data))
                {
                    var name = record.Text < 0 ? null : _reader.GetPointer(record.Text);
                    _joysticks[e.jdevice.which.Data] = VirtualJoystick.Connect(record.Joystick, name);
                }

                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_ADDED:
                // SDL sends one for the joystick first. Not of a recording that left it out
                if (!_joysticks.ContainsKey(e.gdevice.which.Data))
                {
                    var gamepad = new InputRecordingJoystick(IsGamepad: true, default, 0, 0, 0, 0, 0, 0, false, false);
                    _joysticks[e.gdevice.which.Data] = VirtualJoystick.Connect(gamepad, null);
                }

                break;
            case SDL_EventType.SDL_EVENT_JOYSTICK_REMOVED:
                if (_joysticks.TryGetValue(e.jdevice.which.Data, out var removed))
                {
                    // Its events of this frame still have its ID
                    removed.Disconnect();
                }

                break;
            default:
                if (IsJoystickEvent(record.EventType) && _joysticks.TryGetValue(e.jdevice.which.Data, out var joystick))
                {
                    joystick.Set(e);
                }

                break;
        }
    }

    private void MapWindow(ref SDL_Event e)
    {
        ref var windowId = ref GetWindowId(ref e);
        if (!Unsafe.IsNullRef(ref windowId) && _windowIds.TryGetValue(windowId.Data, out var id))
        {
            windowId.Data = id;
        }
    }

    private static ref SDL_WindowID GetWindowId(ref SDL_Event e)
    {
        switch ((SDL_EventType)e.type)
        {
            case >= SDL_EventType.SDL_EVENT_WINDOW_FIRST and <= SDL_EventType.SDL_EVENT_WINDOW_LAST:
                return ref e.window.windowID;
            case SDL_EventType.SDL_EVENT_KEY_DOWN or SDL_EventType.SDL_EVENT_KEY_UP:
                return ref e.key.windowID;
            case SDL_EventType.SDL_EVENT_TEXT_EDITING:
                return ref e.edit.windowID;
            case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                return ref e.text.windowID;
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
                return ref e.motion.windowID;
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP:
                return ref e.button.windowID;
            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                return ref e.wheel.windowID;
            case >= SDL_EventType.SDL_EVENT_FINGER_DOWN and <= SDL_EventType.SDL_EVENT_FINGER_CANCELED:
                return ref e.tfinger.windowID;
            case >= SDL_EventType.SDL_EVENT_PINCH_BEGIN and <= SDL_EventType.SDL_EVENT_PINCH_END:
                return ref e.pinch.windowID;
            case SDL_EventType.SDL_EVENT_PEN_PROXIMITY_IN or SDL_EventType.SDL_EVENT_PEN_PROXIMITY_OUT:
                return ref e.pproximity.windowID;
            case SDL_EventType.SDL_EVENT_PEN_DOWN or SDL_EventType.SDL_EVENT_PEN_UP:
                return ref e.ptouch.windowID;
            case SDL_EventType.SDL_EVENT_PEN_BUTTON_DOWN or SDL_EventType.SDL_EVENT_PEN_BUTTON_UP:
                return ref e.pbutton.windowID;
            case SDL_EventType.SDL_EVENT_PEN_MOTION:
                return ref e.pmotion.windowID;
            case SDL_EventType.SDL_EVENT_PEN_AXIS:
                return ref e.paxis.windowID;
            default:
                return ref Unsafe.NullRef<SDL_WindowID>();
        }
    }

    // Past what's only for the application's own questions, and what doesn't need doing: the windows and the start's commands are known from
    // the start. Where the mouse was is still the latest, for when the application asks at another time than the recorded run
    private void SkipUntilPlayable()
    {
        var position = _position;
        while (_reader.TryRead(ref position, out var record) &&
               record.Kind is InputRecordKind.Window or
                   InputRecordKind.StartCommand or
                   InputRecordKind.MousePosition or
                   InputRecordKind.ClipboardText or
                   InputRecordKind.JobsFinished)
        {
            _position = position;
            if (record.Kind == InputRecordKind.MousePosition)
            {
                _mousePosition = record.MousePosition;
            }
        }

        if (!HasPlayableRecord(_position))
        {
            IsEnded = true;
        }
    }

    private bool HasPlayableRecord(int position)
    {
        while (_reader.TryRead(ref position, out var record))
        {
            if (record.Kind is InputRecordKind.Event or InputRecordKind.Frame)
            {
                return true;
            }

            if (record.Kind == InputRecordKind.End)
            {
                return false;
            }
        }

        return false;
    }

    // Only the next one, so that what the recorded run asked later stays for later
    private bool TryTake(InputRecordKind kind, out InputRecord record)
    {
        var position = _position;
        while (_reader.TryRead(ref position, out record))
        {
            if (record.Kind == kind)
            {
                _position = position;
                return true;
            }

            if (record.Kind is not (InputRecordKind.Window or InputRecordKind.StartCommand))
            {
                break;
            }
        }

        record = default;
        return false;
    }

    // One of SDL's virtual joysticks, open so that its buttons and axes can be set
    private sealed class VirtualJoystick
    {
        private readonly bool _isGamepad;
        private SDL_Joystick* _handle;

        public uint Id { get; }

        private VirtualJoystick(
            uint id,
            SDL_Joystick* handle,
            bool isGamepad)
        {
            Id = id;
            _handle = handle;
            _isGamepad = isGamepad;
        }

        public static VirtualJoystick Connect(in InputRecordingJoystick joystick, byte* name)
        {
            var description = default(SDL_VirtualJoystickDesc);
            description.version = (uint)sizeof(SDL_VirtualJoystickDesc);
            description.vendor_id = joystick.Vendor;
            description.product_id = joystick.Product;
            description.name = name == null ? (CString)"Replayed joystick"u8 : new CString(name);
            if (joystick.IsGamepad)
            {
                // All of a gamepad's buttons and axes, in SDL's order, as a test's gamepad has them
                description.type = (ushort)SDL_JoystickType.SDL_JOYSTICK_TYPE_GAMEPAD;
                description.naxes = (ushort)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_COUNT;
                description.nbuttons = (ushort)SDL_GamepadButton.SDL_GAMEPAD_BUTTON_COUNT;
            }
            else
            {
                description.type = (ushort)joystick.Type;
                description.naxes = (ushort)joystick.AxesCount;
                description.nbuttons = (ushort)joystick.ButtonsCount;
                description.nhats = (ushort)joystick.HatsCount;
                description.nballs = (ushort)joystick.BallsCount;
            }

            // So that the application can tell that it rumbles, as it could
            if (joystick.CanRumble)
            {
                description.Rumble = new FnPtr_VoidPtr_Ushort_Ushort_CBool(&Rumble);
            }

            if (joystick.CanRumbleTriggers)
            {
                description.RumbleTriggers = new FnPtr_VoidPtr_Ushort_Ushort_CBool(&Rumble);
            }

            var id = SDL_AttachVirtualJoystick(&description);
            var handle = id.Data == 0 ? null : SDL_OpenJoystick(id);
            if (handle == null)
            {
                // The application gets its events, but SDL doesn't have it
                Error.NativeFunctionFailed(nameof(SDL_AttachVirtualJoystick));
            }

            return new VirtualJoystick(id.Data, handle, joystick.IsGamepad);
        }

        public void Disconnect()
        {
            if (_handle == null)
            {
                return;
            }

            SDL_CloseJoystick(_handle);
            _handle = null;
            _ = SDL_DetachVirtualJoystick(new SDL_JoystickID { Data = Id });
        }

        // A gamepad's buttons and axes are its own, which are also its joystick's in a test's gamepad, and not those of the recorded one
        public void Set(in SDL_Event e)
        {
            if (_handle == null)
            {
                return;
            }

            switch ((SDL_EventType)e.type)
            {
                case SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION when _isGamepad:
                    var axisValue = GetJoystickAxisValue((SDL_GamepadAxis)e.gaxis.axis, e.gaxis.value);
                    _ = SDL_SetJoystickVirtualAxis(_handle, e.gaxis.axis, axisValue);
                    break;
                case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN or SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP when _isGamepad:
                    _ = SDL_SetJoystickVirtualButton(_handle, e.gbutton.button, e.gbutton.down);
                    break;
                case SDL_EventType.SDL_EVENT_JOYSTICK_AXIS_MOTION when !_isGamepad:
                    _ = SDL_SetJoystickVirtualAxis(_handle, e.jaxis.axis, e.jaxis.value);
                    break;
                case SDL_EventType.SDL_EVENT_JOYSTICK_BUTTON_DOWN or SDL_EventType.SDL_EVENT_JOYSTICK_BUTTON_UP when !_isGamepad:
                    _ = SDL_SetJoystickVirtualButton(_handle, e.jbutton.button, e.jbutton.down);
                    break;
                case SDL_EventType.SDL_EVENT_JOYSTICK_HAT_MOTION when !_isGamepad:
                    _ = SDL_SetJoystickVirtualHat(_handle, e.jhat.hat, e.jhat.value);
                    break;
                case SDL_EventType.SDL_EVENT_JOYSTICK_BALL_MOTION when !_isGamepad:
                    _ = SDL_SetJoystickVirtualBall(_handle, e.jball.ball, e.jball.xrel, e.jball.yrel);
                    break;
            }
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
        private static CBool Rumble(
            void* userData,
            ushort lowFrequency,
            ushort highFrequency)
        {
            return true;
        }
    }
}
