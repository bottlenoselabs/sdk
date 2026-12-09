// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Text;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Reads a recording of input, from <see cref="InputRecorder" />: all of it at once, into memory that doesn't move, so that events can point
///     to their text in it.
/// </summary>
internal sealed unsafe class InputRecordingReader
{
    private readonly byte[] _bytes;
    private readonly int _end;
    private readonly int _firstRecord;

    /// <summary>
    ///     Gets the seed of <see cref="Application.Random" /> in the recorded run.
    /// </summary>
    public long RandomSeed { get; }

    /// <summary>
    ///     Gets when the recording started, in UTC.
    /// </summary>
    public DateTime StartTime { get; }

    /// <summary>
    ///     Gets what ran and where, as at the start of its log file.
    /// </summary>
    public string Description { get; }

    /// <summary>
    ///     Gets the IDs of the windows that the recorded run created, in the order it created them.
    /// </summary>
    public ImmutableArray<uint> WindowIds { get; }

    /// <summary>
    ///     Gets the commands that the recorded run ran when it started, in order: a replay runs these instead of its own.
    /// </summary>
    public ImmutableArray<string> StartCommands { get; }

    /// <summary>
    ///     Gets the number of frames.
    /// </summary>
    public int FrameCount { get; }

    /// <summary>
    ///     Gets the application's time of all frames together.
    /// </summary>
    public TimeSpan Time { get; }

    /// <summary>
    ///     Gets why the recording ended, or <c>null</c> if it ended with its application, such as in a crash.
    /// </summary>
    public InputRecordingEnd? EndReason { get; }

    /// <summary>
    ///     Gets where the records start, for <see cref="TryRead" />.
    /// </summary>
    public int FirstRecord => _firstRecord;

    private InputRecordingReader(byte[] bytes)
    {
        _bytes = bytes;
        var magic = InputRecordingFormat.Magic;
        var headerSize = magic.Length + sizeof(int) + (2 * sizeof(long)) + sizeof(int);
        if (bytes.Length < headerSize || !bytes.AsSpan(0, magic.Length).SequenceEqual(magic))
        {
            throw new InvalidDataException("It isn't a recording of input.");
        }

        var version = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(magic.Length));
        if (version is < InputRecordingFormat.OldestReplayableVersion or > InputRecordingFormat.Version)
        {
            throw new InvalidDataException(
                $"It's a recording of version {version}, and this version of DNA Engine replays versions {InputRecordingFormat.OldestReplayableVersion} to {InputRecordingFormat.Version}.");
        }

        RandomSeed = BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(magic.Length + sizeof(int)));
        StartTime = new DateTime(BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(magic.Length + sizeof(int) + sizeof(long))), DateTimeKind.Utc);
        var descriptionLength = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(headerSize - sizeof(int)));
        if (descriptionLength < 0 || headerSize + descriptionLength > bytes.Length)
        {
            throw new InvalidDataException("Its header is cut off.");
        }

        Description = Encoding.UTF8.GetString(bytes, headerSize, descriptionLength);
        _firstRecord = headerSize + descriptionLength;

        // All at once, so that a replay doesn't fail halfway. A record that's cut off is of a run that ended while it wrote, and the end
        _end = bytes.Length;
        var windowIds = ImmutableArray.CreateBuilder<uint>();
        var startCommands = ImmutableArray.CreateBuilder<string>();
        var position = _firstRecord;
        while (TryRead(ref position, out var record))
        {
            switch (record.Kind)
            {
                case InputRecordKind.Window:
                    windowIds.Add(record.WindowId);
                    break;
                case InputRecordKind.Frame:
                    FrameCount++;
                    Time += record.DeltaTime;
                    break;
                case InputRecordKind.End:
                    EndReason = record.EndReason;
                    break;
                case InputRecordKind.StartCommand:
                    startCommands.Add(GetText(record));
                    break;
            }
        }

        _end = position;
        WindowIds = windowIds.ToImmutable();
        StartCommands = startCommands.ToImmutable();
    }

    /// <summary>
    ///     Reads a recording.
    /// </summary>
    /// <param name="path">Its file.</param>
    /// <returns>The reader.</returns>
    /// <exception cref="IOException">The file can't be read.</exception>
    /// <exception cref="InvalidDataException">The file isn't a recording that this version of the engine can replay.</exception>
    public static InputRecordingReader Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (stream.Length > InputRecordingFormat.MaximumSize * 2)
        {
            throw new InvalidDataException($"It's larger than a recording can be: {stream.Length} bytes.");
        }

        // Where the garbage collector doesn't move it
        var bytes = GC.AllocateUninitializedArray<byte>((int)stream.Length, pinned: true);
        stream.ReadExactly(bytes);
        return new InputRecordingReader(bytes);
    }

    /// <summary>
    ///     Reads a recording from memory, such as in a test.
    /// </summary>
    /// <param name="bytes">The recording.</param>
    /// <returns>The reader.</returns>
    /// <exception cref="InvalidDataException">It isn't a recording that this version of the engine can replay.</exception>
    public static InputRecordingReader Read(ReadOnlySpan<byte> bytes)
    {
        var pinnedBytes = GC.AllocateUninitializedArray<byte>(bytes.Length, pinned: true);
        bytes.CopyTo(pinnedBytes);
        return new InputRecordingReader(pinnedBytes);
    }

    /// <summary>
    ///     Reads the record at a position, and moves past it.
    /// </summary>
    /// <param name="position">Where the record starts, from <see cref="FirstRecord" />.</param>
    /// <param name="record">The record.</param>
    /// <returns><c>true</c> if there's one; otherwise, <c>false</c> at the end.</returns>
    /// <exception cref="InvalidDataException">There's something at the position that isn't a record.</exception>
    public bool TryRead(ref int position, out InputRecord record)
    {
        record = default;
        if (position >= _end)
        {
            return false;
        }

        var start = position;
        var kind = (InputRecordKind)_bytes[position];
        var reader = new Reader(_bytes, position + 1, _end);
        switch (kind)
        {
            case InputRecordKind.Event:
                if (!reader.TryRead(out int eventType))
                {
                    return false;
                }

                var type = (SDL_EventType)eventType;
                var size = InputRecordingFormat.GetEventSize(type);
                if (size == 0)
                {
                    throw new InvalidDataException($"The recording has an event that isn't recorded, {type}, at byte {start}.");
                }

                reader = new Reader(_bytes, position + 1, _end);
                if (!reader.TrySkip(size))
                {
                    return false;
                }

                var text = -1;
                var touchDeviceType = SDL_TouchDeviceType.SDL_TOUCH_DEVICE_INVALID;
                var joystick = default(InputRecordingJoystick);
                switch (type)
                {
                    case SDL_EventType.SDL_EVENT_TEXT_INPUT or SDL_EventType.SDL_EVENT_TEXT_EDITING:
                        if (!reader.TryReadText(out text))
                        {
                            return false;
                        }

                        break;
                    case SDL_EventType.SDL_EVENT_FINGER_DOWN or
                        SDL_EventType.SDL_EVENT_FINGER_UP or
                        SDL_EventType.SDL_EVENT_FINGER_MOTION or
                        SDL_EventType.SDL_EVENT_FINGER_CANCELED:
                        if (!reader.TryRead(out int touchDevice))
                        {
                            return false;
                        }

                        touchDeviceType = (SDL_TouchDeviceType)touchDevice;
                        break;
                    case SDL_EventType.SDL_EVENT_JOYSTICK_ADDED:
                        if (!reader.TryReadJoystick(out joystick, out text))
                        {
                            return false;
                        }

                        break;
                }

                record = new InputRecord(kind, type, position + 1, size, text, touchDeviceType, joystick);
                break;
            case InputRecordKind.Frame:
                if (!reader.TryRead(out long ticks))
                {
                    return false;
                }

                record = new InputRecord(kind) { DeltaTime = new TimeSpan(ticks) };
                break;
            case InputRecordKind.Window:
                if (!reader.TryRead(out int windowId))
                {
                    return false;
                }

                record = new InputRecord(kind) { WindowId = (uint)windowId };
                break;
            case InputRecordKind.MousePosition:
                if (!reader.TryRead(out int x) || !reader.TryRead(out int y))
                {
                    return false;
                }

                record = new InputRecord(kind) { MousePosition = new Vector2(BitConverter.Int32BitsToSingle(x), BitConverter.Int32BitsToSingle(y)) };
                break;
            case InputRecordKind.ClipboardText or InputRecordKind.StartCommand:
                if (!reader.TryRead(out int length) || length < 0 || !reader.TrySkip(length))
                {
                    return false;
                }

                record = new InputRecord(kind) { Text = reader.Position - length, TextLength = length };
                break;
            case InputRecordKind.End:
                if (!reader.TryRead(out byte reason))
                {
                    return false;
                }

                record = new InputRecord(kind) { EndReason = (InputRecordingEnd)reason };
                break;
            case InputRecordKind.JobsFinished:
                var jobsStart = reader.Position;
                if (!reader.TryReadJobsFinished(out var scheduledCount, start))
                {
                    return false;
                }

                record = new InputRecord(kind, Offset: jobsStart, Size: reader.Position - jobsStart) { JobsScheduledCount = scheduledCount };
                break;
            default:
                throw new InvalidDataException($"The recording has something unknown at byte {start}: {(byte)kind}.");
        }

        position = reader.Position;
        return true;
    }

    /// <summary>
    ///     Gets the event of a record, as it was recorded.
    /// </summary>
    /// <param name="record">The record, of an event.</param>
    /// <returns>The event, which points to its text in the recording.</returns>
    public SDL_Event GetEvent(in InputRecord record)
    {
        var e = default(SDL_Event);
        _bytes.AsSpan(record.Offset, record.Size).CopyTo(MemoryMarshal.AsBytes(new Span<SDL_Event>(ref e)));
        switch (record.EventType)
        {
            case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                e.text.text = new CString(GetPointer(record.Text));
                break;
            case SDL_EventType.SDL_EVENT_TEXT_EDITING:
                e.edit.text = new CString(GetPointer(record.Text));
                break;
        }

        return e;
    }

    public void GetJobsFinished(in InputRecord record, List<long> numbers)
    {
        numbers.Clear();
        var reader = new Reader(_bytes, record.Offset, record.Offset + record.Size);
        _ = reader.TryReadVariableLength(out _);
        _ = reader.TryReadVariableLength(out var rangeCount);
        var previousEnd = 0L;
        for (var i = 0L; i < rangeCount; i++)
        {
            _ = reader.TryReadVariableLength(out var gap);
            _ = reader.TryReadVariableLength(out var length);
            var start = previousEnd + gap;
            for (var number = start; number < start + length; number++)
            {
                numbers.Add(number);
            }

            previousEnd = start + length;
        }
    }

    /// <summary>
    ///     Gets a pointer to a text in the recording, which ends with a 0, such as a joystick's name.
    /// </summary>
    /// <param name="offset">Where the text starts.</param>
    /// <returns>The pointer, which stays valid as long as the reader.</returns>
    public byte* GetPointer(int offset)
    {
        return (byte*)Unsafe.AsPointer(ref _bytes[offset]);
    }

    /// <summary>
    ///     Gets the text of a record, such as the clipboard's, or a command's.
    /// </summary>
    /// <param name="record">The record.</param>
    /// <returns>The text.</returns>
    public string GetText(in InputRecord record)
    {
        return Encoding.UTF8.GetString(_bytes, record.Text, record.TextLength);
    }

    // Of what's left of the file, and never further
    private ref struct Reader(
        byte[] bytes,
        int position,
        int end)
    {
        public int Position { get; private set; } = position;

        public bool TryRead(out byte value)
        {
            value = 0;
            if (Position + 1 > end)
            {
                return false;
            }

            value = bytes[Position];
            Position++;
            return true;
        }

        public bool TryRead(out short value)
        {
            value = 0;
            if (Position + sizeof(short) > end)
            {
                return false;
            }

            value = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(Position));
            Position += sizeof(short);
            return true;
        }

        public bool TryRead(out int value)
        {
            value = 0;
            if (Position + sizeof(int) > end)
            {
                return false;
            }

            value = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(Position));
            Position += sizeof(int);
            return true;
        }

        public bool TryRead(out long value)
        {
            value = 0;
            if (Position + sizeof(long) > end)
            {
                return false;
            }

            value = BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(Position));
            Position += sizeof(long);
            return true;
        }

        public bool TrySkip(int count)
        {
            if (count < 0 || Position + count > end)
            {
                return false;
            }

            Position += count;
            return true;
        }

        public bool TryReadVariableLength(out long value)
        {
            value = 0;
            for (var shift = 0; shift < 64; shift += 7)
            {
                if (!TryRead(out byte part))
                {
                    return false;
                }

                value |= (long)(part & 0x7F) << shift;
                if ((part & 0x80) == 0)
                {
                    return value >= 0;
                }
            }

            return false;
        }

        public bool TryReadJobsFinished(out long scheduledCount, int recordStart)
        {
            if (!TryReadVariableLength(out scheduledCount) || !TryReadVariableLength(out var rangeCount))
            {
                return false;
            }

            var previousEnd = 0L;
            var jobCount = 0L;
            for (var i = 0L; i < rangeCount; i++)
            {
                if (!TryReadVariableLength(out var gap) || !TryReadVariableLength(out var length))
                {
                    return false;
                }

                var start = previousEnd + gap;
                if (start < 1 ||
                    start > scheduledCount ||
                    length < 1 ||
                    length > scheduledCount - start + 1 ||
                    length > InputRecordingFormat.MaximumJobsFinished - jobCount)
                {
                    throw new InvalidDataException($"The recording has jobs that can't have finished at byte {recordStart}.");
                }

                previousEnd = start + length;
                jobCount += length;
            }

            return true;
        }

        // Returns where the text starts. It ends with a 0
        public bool TryReadText(out int text)
        {
            text = -1;
            if (!TryRead(out int length) || length < 0 || Position + length + 1 > end || bytes[Position + length] != 0)
            {
                return false;
            }

            text = Position;
            Position += length + 1;
            return true;
        }

        public bool TryReadJoystick(out InputRecordingJoystick joystick, out int name)
        {
            joystick = default;
            name = -1;
            if (!TryRead(out byte isGamepad) ||
                !TryRead(out short type) ||
                !TryRead(out short vendor) ||
                !TryRead(out short product) ||
                !TryRead(out int axesCount) ||
                !TryRead(out int buttonsCount) ||
                !TryRead(out int hatsCount) ||
                !TryRead(out int ballsCount) ||
                !TryRead(out byte canRumble) ||
                !TryRead(out byte canRumbleTriggers) ||
                !TryReadText(out name))
            {
                return false;
            }

            joystick = new InputRecordingJoystick(
                isGamepad != 0,
                (SDL_JoystickType)type,
                (ushort)vendor,
                (ushort)product,
                axesCount,
                buttonsCount,
                hatsCount,
                ballsCount,
                canRumble != 0,
                canRumbleTriggers != 0);
            return true;
        }
    }
}

/// <summary>
///     A record of an input recording, from <see cref="InputRecordingReader.TryRead" />.
/// </summary>
internal readonly record struct InputRecord(
    InputRecordKind Kind,
    SDL_EventType EventType = default,
    int Offset = 0,
    int Size = 0,
    int Text = -1,
    SDL_TouchDeviceType TouchDeviceType = SDL_TouchDeviceType.SDL_TOUCH_DEVICE_INVALID,
    InputRecordingJoystick Joystick = default)
{
    /// <summary>
    ///     Gets the time of a frame.
    /// </summary>
    public TimeSpan DeltaTime { get; init; }

    /// <summary>
    ///     Gets SDL's ID of a window that was created.
    /// </summary>
    public uint WindowId { get; init; }

    /// <summary>
    ///     Gets where the mouse was.
    /// </summary>
    public Vector2 MousePosition { get; init; }

    /// <summary>
    ///     Gets the length of the clipboard's text, or of a command, in bytes.
    /// </summary>
    public int TextLength { get; init; }

    /// <summary>
    ///     Gets why the recording ended.
    /// </summary>
    public InputRecordingEnd EndReason { get; init; }

    public long JobsScheduledCount { get; init; }
}
