// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe class InputRecorder : IDisposable
{
    private readonly Lock _lock = new();
    private readonly SafeFileHandle _handle;
    private readonly long _maximumSize;
    private readonly TimeSpan _maximumTime;
    private readonly Action<InputRecordingEnd>? _stopped;
    private byte[] _bytes = new byte[16 * 1024];
    private int _byteCount;
    private long _size;
    private TimeSpan _time;
    private bool _isClosed;

    public string FilePath { get; }

    public bool IsRecording => !_isClosed;

    private InputRecorder(
        string filePath,
        SafeFileHandle handle,
        long maximumSize,
        TimeSpan maximumTime,
        Action<InputRecordingEnd>? stopped)
    {
        FilePath = filePath;
        _handle = handle;
        _maximumSize = maximumSize;
        _maximumTime = maximumTime;
        _stopped = stopped;
    }

    public static Result<InputRecorder> Create(
        string filePath,
        long randomSeed,
        string description,
        Action<InputRecordingEnd>? stopped = null,
        long maximumSize = InputRecordingFormat.MaximumSize,
        TimeSpan? maximumTime = null)
    {
        try
        {
            var handle = File.OpenHandle(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            return Create(handle, filePath, randomSeed, description, stopped, maximumSize, maximumTime);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new Error(ErrorCode.FileUnwritable, e.Message);
        }
    }

    public static Result<InputRecorder> Create(
        SafeFileHandle handle,
        string filePath,
        long randomSeed,
        string description,
        Action<InputRecordingEnd>? stopped = null,
        long maximumSize = InputRecordingFormat.MaximumSize,
        TimeSpan? maximumTime = null)
    {
        var recorder = new InputRecorder(filePath, handle, maximumSize, maximumTime ?? InputRecordingFormat.MaximumTime, stopped);
        try
        {
            recorder.WriteHeader(randomSeed, description);
            return recorder;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            recorder.Dispose();
            return new Error(ErrorCode.FileUnwritable, e.Message);
        }
    }

    public void RecordEvent(in SDL_Event e, SDL_TouchDeviceType touchDeviceType = default)
    {
        var type = (SDL_EventType)e.type;
        var size = InputRecordingFormat.GetEventSize(type);
        if (size == 0)
        {
            return;
        }

        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            AppendEvent(e, size);
            switch (type)
            {
                case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                    AppendText(MemoryMarshal.CreateReadOnlySpanFromNullTerminated((byte*)(IntPtr)e.text.text));
                    break;
                case SDL_EventType.SDL_EVENT_TEXT_EDITING:
                    AppendText(MemoryMarshal.CreateReadOnlySpanFromNullTerminated((byte*)(IntPtr)e.edit.text));
                    break;
                case SDL_EventType.SDL_EVENT_FINGER_DOWN or
                    SDL_EventType.SDL_EVENT_FINGER_UP or
                    SDL_EventType.SDL_EVENT_FINGER_MOTION or
                    SDL_EventType.SDL_EVENT_FINGER_CANCELED:
                    AppendInt32((int)touchDeviceType);
                    break;
                case SDL_EventType.SDL_EVENT_JOYSTICK_ADDED:
                    AppendJoystick(new InputRecordingJoystick(IsGamepad: true, default, 0, 0, 0, 0, 0, 0, false, false), default);
                    break;
            }
        }
    }

    public void RecordJoystickAdded(
        in SDL_Event e,
        in InputRecordingJoystick joystick,
        ReadOnlySpan<byte> name)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            AppendEvent(e, sizeof(SDL_JoyDeviceEvent));
            AppendJoystick(joystick, name);
        }
    }

    public void RecordFrame(TimeSpan deltaTime)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            _time += deltaTime;
            AppendKind(InputRecordKind.Frame);
            AppendInt64(deltaTime.Ticks);
            WriteRecords();
            if (_isClosed)
            {
                return;
            }

            if (_time >= _maximumTime)
            {
                Stop(InputRecordingEnd.TimeLimit);
            }
            else if (_size >= _maximumSize)
            {
                Stop(InputRecordingEnd.SizeLimit);
            }
        }
    }

    public void RecordWindow(uint windowId)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            AppendKind(InputRecordKind.Window);
            AppendInt32((int)windowId);
        }
    }

    public void RecordMousePosition(Vector2 position)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            AppendKind(InputRecordKind.MousePosition);
            AppendInt32(BitConverter.SingleToInt32Bits(position.X));
            AppendInt32(BitConverter.SingleToInt32Bits(position.Y));
        }
    }

    public void RecordClipboardText(string text)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            AppendKind(InputRecordKind.ClipboardText);
            AppendString(text);
        }
    }

    public void RecordPlayersLanguages(IReadOnlyList<string> languages)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            AppendKind(InputRecordKind.PlayersLanguages);
            AppendString(string.Join(InputRecordingFormat.LanguagesSeparator, languages));
        }
    }

    public void RecordStartCommand(string line)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            AppendKind(InputRecordKind.StartCommand);
            AppendString(line);
        }
    }

    public void RecordJobsFinished(long scheduledCount, ReadOnlySpan<long> numbers)
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return;
            }

            AppendKind(InputRecordKind.JobsFinished);
            AppendVariableLength(scheduledCount);
            var rangeCount = 0;
            for (var i = 0; i < numbers.Length; i++)
            {
                if (i == 0 || numbers[i] != numbers[i - 1] + 1)
                {
                    rangeCount++;
                }
            }

            AppendVariableLength(rangeCount);
            var previousEnd = 0L;
            var start = 0;
            while (start < numbers.Length)
            {
                var end = start + 1;
                while (end < numbers.Length && numbers[end] == numbers[end - 1] + 1)
                {
                    end++;
                }

                AppendVariableLength(numbers[start] - previousEnd);
                AppendVariableLength(end - start);
                previousEnd = numbers[end - 1] + 1;
                start = end;
            }
        }
    }

    public void Flush()
    {
        lock (_lock)
        {
            if (!_isClosed)
            {
                WriteRecords();
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (!_isClosed)
            {
                Close(InputRecordingEnd.Exited);
            }
        }
    }

    private void WriteHeader(long randomSeed, string description)
    {
        Append(InputRecordingFormat.Magic);
        AppendInt32(InputRecordingFormat.Version);
        AppendInt64(randomSeed);
        AppendInt64(DateTime.UtcNow.Ticks);
        AppendString(description);
        WriteRecords();
    }

    private void Stop(InputRecordingEnd reason)
    {
        Close(reason);
        _stopped?.Invoke(reason);
    }

    private void Close(InputRecordingEnd reason)
    {
        AppendKind(InputRecordKind.End);
        Append((byte)reason);
        WriteRecords();
        _isClosed = true;
        _handle.Dispose();
    }

    private void WriteRecords()
    {
        try
        {
            RandomAccess.Write(_handle, _bytes.AsSpan(0, _byteCount), _size);
            _size += _byteCount;
        }
        catch (IOException)
        {
            _isClosed = true;
            _handle.Dispose();
        }

        _byteCount = 0;
    }

    private void AppendEvent(in SDL_Event e, int size)
    {
        AppendKind(InputRecordKind.Event);
        var recorded = e;
        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                recorded.text.text = default;
                break;
            case SDL_EventType.SDL_EVENT_TEXT_EDITING:
                recorded.edit.text = default;
                break;
        }

        Append(MemoryMarshal.AsBytes(new ReadOnlySpan<SDL_Event>(in recorded))[..size]);
    }

    private void AppendString(string text)
    {
        var length = Encoding.UTF8.GetByteCount(text);
        AppendInt32(length);
        Reserve(length);
        _byteCount += Encoding.UTF8.GetBytes(text, _bytes.AsSpan(_byteCount));
    }

    private void AppendText(ReadOnlySpan<byte> text)
    {
        AppendInt32(text.Length);
        Append(text);
        Append(0);
    }

    private void AppendJoystick(in InputRecordingJoystick joystick, ReadOnlySpan<byte> name)
    {
        Append(joystick.IsGamepad ? (byte)1 : (byte)0);
        AppendInt16((short)joystick.Type);
        AppendInt16((short)joystick.Vendor);
        AppendInt16((short)joystick.Product);
        AppendInt32(joystick.AxesCount);
        AppendInt32(joystick.ButtonsCount);
        AppendInt32(joystick.HatsCount);
        AppendInt32(joystick.BallsCount);
        Append(joystick.CanRumble ? (byte)1 : (byte)0);
        Append(joystick.CanRumbleTriggers ? (byte)1 : (byte)0);
        AppendText(name);
    }

    private void AppendKind(InputRecordKind kind)
    {
        Append((byte)kind);
    }

    private void Append(byte value)
    {
        Reserve(1);
        _bytes[_byteCount++] = value;
    }

    private void AppendInt16(short value)
    {
        Reserve(sizeof(short));
        BinaryPrimitives.WriteInt16LittleEndian(_bytes.AsSpan(_byteCount), value);
        _byteCount += sizeof(short);
    }

    private void AppendInt32(int value)
    {
        Reserve(sizeof(int));
        BinaryPrimitives.WriteInt32LittleEndian(_bytes.AsSpan(_byteCount), value);
        _byteCount += sizeof(int);
    }

    private void AppendInt64(long value)
    {
        Reserve(sizeof(long));
        BinaryPrimitives.WriteInt64LittleEndian(_bytes.AsSpan(_byteCount), value);
        _byteCount += sizeof(long);
    }

    private void AppendVariableLength(long value)
    {
        var remaining = (ulong)value;
        while (remaining >= 0x80)
        {
            Append((byte)(remaining | 0x80));
            remaining >>= 7;
        }

        Append((byte)remaining);
    }

    private void Append(ReadOnlySpan<byte> bytes)
    {
        Reserve(bytes.Length);
        bytes.CopyTo(_bytes.AsSpan(_byteCount));
        _byteCount += bytes.Length;
    }

    private void Reserve(int count)
    {
        if (_byteCount + count > _bytes.Length)
        {
            Array.Resize(ref _bytes, Math.Max(_bytes.Length * 2, _byteCount + count));
        }
    }
}
