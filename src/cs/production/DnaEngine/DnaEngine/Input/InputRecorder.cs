// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Writes what the player does to a file, so that a replay can do it again: the events of the player's devices and of what the player
///     does to the windows, the time of each frame, and what the application asks of the mouse and the clipboard. See
///     <see cref="InputRecordingFormat" />.
/// </summary>
/// <remarks>
///     <para>
///         The records of a frame are one write to the operating system, without a buffer in the process that a crash would lose. Recording makes
///         no garbage.
///     </para>
/// </remarks>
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

    /// <summary>
    ///     Gets the full path of the file.
    /// </summary>
    public string FilePath { get; }

    /// <summary>
    ///     Gets a value indicating whether it still records: until the application exits, or the recording reaches its limits.
    /// </summary>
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

    /// <summary>
    ///     Starts a recording in a new file.
    /// </summary>
    /// <param name="filePath">The file's full path. There can't be a file there yet.</param>
    /// <param name="randomSeed">The seed of <see cref="Application.Random" />, which a replay gives it too.</param>
    /// <param name="description">What runs and where, as at the start of the log file.</param>
    /// <param name="stopped">Called once if the recording reaches its limits, before the application exits.</param>
    /// <param name="maximumSize">The size it stops at.</param>
    /// <param name="maximumTime">The application's time it stops at.</param>
    /// <returns>The recorder.</returns>
    /// <exception cref="IOException">The file can't be created, or written.</exception>
    public static InputRecorder Create(
        string filePath,
        long randomSeed,
        string description,
        Action<InputRecordingEnd>? stopped = null,
        long maximumSize = InputRecordingFormat.MaximumSize,
        TimeSpan? maximumTime = null)
    {
        var handle = File.OpenHandle(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        return Create(handle, filePath, randomSeed, description, stopped, maximumSize, maximumTime);
    }

    /// <summary>
    ///     Starts a recording in a file that was created for it.
    /// </summary>
    /// <param name="handle">The file, empty and open for writing. The recorder closes it.</param>
    /// <param name="filePath">The file's full path.</param>
    /// <param name="randomSeed">The seed of <see cref="Application.Random" />, which a replay gives it too.</param>
    /// <param name="description">What runs and where, as at the start of the log file.</param>
    /// <param name="stopped">Called once if the recording reaches its limits, before the application exits.</param>
    /// <param name="maximumSize">The size it stops at.</param>
    /// <param name="maximumTime">The application's time it stops at.</param>
    /// <returns>The recorder.</returns>
    /// <exception cref="IOException">The file can't be written.</exception>
    public static InputRecorder Create(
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
        catch
        {
            recorder.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Records an event, before the application handles it, if it's of the player. A joystick that's connected is recorded with
    ///     <see cref="RecordJoystickAdded" /> instead.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <param name="touchDeviceType">The device of a touch event, which a replay can't ask SDL for.</param>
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
                    // Without what it's like: one that a replay connects is like a gamepad without a name
                    AppendJoystick(new InputRecordingJoystick(IsGamepad: true, default, 0, 0, 0, 0, 0, 0, false, false), default);
                    break;
            }
        }
    }

    /// <summary>
    ///     Records the event of a joystick or a gamepad that's connected, with what it's like, before the application handles it.
    /// </summary>
    /// <param name="e">The event, <c>SDL_EVENT_JOYSTICK_ADDED</c>.</param>
    /// <param name="joystick">What it's like.</param>
    /// <param name="name">Its name, in UTF-8.</param>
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

    /// <summary>
    ///     Records a frame, after its events and before the application updates, and writes the records so far to the file. The recording stops
    ///     after the frame that reaches one of its limits.
    /// </summary>
    /// <param name="deltaTime">The frame's time.</param>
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

    /// <summary>
    ///     Records a window that the application created.
    /// </summary>
    /// <param name="windowId">SDL's ID of the window.</param>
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

    /// <summary>
    ///     Records where the mouse was when the application asked.
    /// </summary>
    /// <param name="position">The position.</param>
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

    /// <summary>
    ///     Records the clipboard's text when the application asked.
    /// </summary>
    /// <param name="text">The text.</param>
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

    /// <summary>
    ///     Records a command that the application ran when it started, before its first frame.
    /// </summary>
    /// <param name="line">The command, as it was typed.</param>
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

    /// <summary>
    ///     Writes the records of the frame so far, such as when an exception ends the application, so that a replay has the event that caused it.
    /// </summary>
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

    /// <summary>
    ///     Writes that the application exited, and closes the file.
    /// </summary>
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
            // Such as a disk that's full. The application goes on without a recording
            _isClosed = true;
            _handle.Dispose();
        }

        _byteCount = 0;
    }

    // Without where a text event's text is in this run: a replay points to it in the recording, after the event. Then the same input is the
    // same recording, without the process's addresses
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

    // Its length, then its UTF-8
    private void AppendString(string text)
    {
        var length = Encoding.UTF8.GetByteCount(text);
        AppendInt32(length);
        Reserve(length);
        _byteCount += Encoding.UTF8.GetBytes(text, _bytes.AsSpan(_byteCount));
    }

    // With a 0 after it, so that a replay can point to it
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

    // Larger only for a frame with more events than any before it
    private void Reserve(int count)
    {
        if (_byteCount + count > _bytes.Length)
        {
            Array.Resize(ref _bytes, Math.Max(_bytes.Length * 2, _byteCount + count));
        }
    }
}
