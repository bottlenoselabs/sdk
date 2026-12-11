// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe class InputReplay : IDisposable
{
    private readonly InputRecordingReader _reader;
    private readonly Dictionary<uint, uint> _windowIds = [];
    private readonly Dictionary<uint, VirtualJoystick> _joysticks = [];
    private int _position;
    private int _createdWindowCount;
    private Vector2 _mousePosition;
    private string _clipboardText = string.Empty;
    private IReadOnlyList<string> _playersLanguages = [];

    public InputRecordingReader Recording => _reader;

    public int PlayedFrameCount { get; private set; }

    public TimeSpan PlayedTime { get; private set; }

    public bool IsEnded { get; private set; }

    public InputReplay(InputRecordingReader reader)
    {
        _reader = reader;
        _position = reader.FirstRecord;
        IsEnded = !HasPlayableRecord(_position);
    }

    public void Dispose()
    {
        foreach (var joystick in _joysticks.Values)
        {
            joystick.Disconnect();
        }

        _joysticks.Clear();
    }

    public void OnWindowCreated(uint windowId)
    {
        var recordedIds = _reader.WindowIds;
        if (_createdWindowCount < recordedIds.Length)
        {
            _windowIds[recordedIds[_createdWindowCount]] = windowId;
        }

        _createdWindowCount++;
    }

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

    public bool TryTakeEvent(out SDL_Event e, out SDL_TouchDeviceType touchDeviceType)
    {
        e = default;
        touchDeviceType = SDL_TouchDeviceType.SDL_TOUCH_DEVICE_INVALID;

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
            e.jdevice.which.Data = joystick.Id;
        }

        return true;
    }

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

    public Vector2 TakeMousePosition()
    {
        if (TryTake(InputRecordKind.MousePosition, out var record))
        {
            _mousePosition = record.MousePosition;
        }

        return _mousePosition;
    }

    public string TakeClipboardText()
    {
        if (TryTake(InputRecordKind.ClipboardText, out var record))
        {
            _clipboardText = _reader.GetText(record);
        }

        return _clipboardText;
    }

    public IReadOnlyList<string> TakePlayersLanguages()
    {
        if (TryTake(InputRecordKind.PlayersLanguages, out var record))
        {
            _playersLanguages = _reader.GetLanguages(record);
        }

        return _playersLanguages;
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

    internal static short GetJoystickAxisValue(SDL_GamepadAxis axis, short value)
    {
        if (axis is not (SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER or SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER) || value < 0)
        {
            return value;
        }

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

    internal static int GetTriggerValue(int joystickValue)
    {
        var fraction = (float)(joystickValue - short.MinValue) / (short.MaxValue - short.MinValue);
        return (int)(fraction * short.MaxValue);
    }

    private static bool IsJoystickEvent(SDL_EventType type)
    {
        return type is >= SDL_EventType.SDL_EVENT_JOYSTICK_AXIS_MOTION and <= SDL_EventType.SDL_EVENT_GAMEPAD_STEAM_HANDLE_UPDATED;
    }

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
                if (!_joysticks.ContainsKey(e.gdevice.which.Data))
                {
                    var gamepad = new InputRecordingJoystick(IsGamepad: true, default, 0, 0, 0, 0, 0, 0, false, false);
                    _joysticks[e.gdevice.which.Data] = VirtualJoystick.Connect(gamepad, null);
                }

                break;
            case SDL_EventType.SDL_EVENT_JOYSTICK_REMOVED:
                if (_joysticks.TryGetValue(e.jdevice.which.Data, out var removed))
                {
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

    private void SkipUntilPlayable()
    {
        var position = _position;
        while (_reader.TryRead(ref position, out var record) &&
               record.Kind is InputRecordKind.Window or
                   InputRecordKind.StartCommand or
                   InputRecordKind.MousePosition or
                   InputRecordKind.ClipboardText or
                   InputRecordKind.JobsFinished or
                   InputRecordKind.PlayersLanguages)
        {
            _position = position;
            if (record.Kind == InputRecordKind.MousePosition)
            {
                _mousePosition = record.MousePosition;
            }
            else if (record.Kind == InputRecordKind.PlayersLanguages)
            {
                _playersLanguages = _reader.GetLanguages(record);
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
