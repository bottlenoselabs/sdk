// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.Bindings.Runtime;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.Tests;

/// <summary>
///     The recording of what a player does, and its replay. Tests that run a game record and replay one; these are of the file.
/// </summary>
public sealed unsafe class InputRecordingTests : IDisposable
{
    private const string Description = "Application: Game 1.0";

    // In Recordings, of the current version
    private const string CommittedRecordingName = "EachKindOfRecord.dnainput";

    private const string Version1RecordingName = "EachKindOfRecordVersion1.dnainput";

    // Of garbage: at most this many measurements of 100 frames each, after 1000 frames
    private const int MeasurementCount = 15;
    private const int MostFrameCount = 1000 + (MeasurementCount * 100);

    private static readonly TimeSpan FrameTime = TimeSpan.FromTicks(166_667);

    // An event of each of SDL's structs that are recorded as they are. Text, touch and joysticks that connect have more, and are recorded
    // with what they have
    private static readonly SDL_EventType[] EventTypeOfEachStruct =
    [
        SDL_EventType.SDL_EVENT_QUIT,
        SDL_EventType.SDL_EVENT_WINDOW_RESIZED,
        SDL_EventType.SDL_EVENT_KEY_DOWN,
        SDL_EventType.SDL_EVENT_KEYBOARD_ADDED,
        SDL_EventType.SDL_EVENT_MOUSE_MOTION,
        SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN,
        SDL_EventType.SDL_EVENT_MOUSE_WHEEL,
        SDL_EventType.SDL_EVENT_MOUSE_ADDED,
        SDL_EventType.SDL_EVENT_JOYSTICK_AXIS_MOTION,
        SDL_EventType.SDL_EVENT_JOYSTICK_BALL_MOTION,
        SDL_EventType.SDL_EVENT_JOYSTICK_HAT_MOTION,
        SDL_EventType.SDL_EVENT_JOYSTICK_BUTTON_DOWN,
        SDL_EventType.SDL_EVENT_JOYSTICK_REMOVED,
        SDL_EventType.SDL_EVENT_JOYSTICK_BATTERY_UPDATED,
        SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION,
        SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN,
        SDL_EventType.SDL_EVENT_GAMEPAD_ADDED,
        SDL_EventType.SDL_EVENT_GAMEPAD_TOUCHPAD_DOWN,
        SDL_EventType.SDL_EVENT_GAMEPAD_SENSOR_UPDATE,
        SDL_EventType.SDL_EVENT_PINCH_BEGIN,
        SDL_EventType.SDL_EVENT_PEN_PROXIMITY_IN,
        SDL_EventType.SDL_EVENT_PEN_DOWN,
        SDL_EventType.SDL_EVENT_PEN_BUTTON_DOWN,
        SDL_EventType.SDL_EVENT_PEN_MOTION,
        SDL_EventType.SDL_EVENT_PEN_AXIS
    ];

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"dnaengine-input-{Guid.NewGuid():N}");
    private readonly List<IntPtr> _texts = [];

    public InputRecordingTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        foreach (var text in _texts)
        {
            Marshal.FreeCoTaskMem(text);
        }

        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void ARecordingHasWhatThePlayerDidInEachFrame()
    {
        var path = GetPath();
        var joystick = new InputRecordingJoystick(
            IsGamepad: false,
            SDL_JoystickType.SDL_JOYSTICK_TYPE_FLIGHT_STICK,
            Vendor: 0x045E,
            Product: 0x028E,
            AxesCount: 2,
            ButtonsCount: 3,
            HatsCount: 1,
            BallsCount: 0,
            CanRumble: true,
            CanRumbleTriggers: false);
        using (var recorder = Create(path, randomSeed: -5))
        {
            recorder.RecordWindow(3);
            recorder.RecordStartCommand("load \"Models/Old crate.glb\"");
            recorder.RecordEvent(KeyDown(3, 'a'));
            recorder.RecordEvent(Text(3, "Grüße, 日本"));
            recorder.RecordEvent(DisplayAdded());
            recorder.RecordFrame(TimeSpan.FromMilliseconds(16));
            recorder.RecordMousePosition(new Vector2(1.5f, -2));
            recorder.RecordClipboardText("Copied ✓");
            recorder.RecordJoystickAdded(JoystickAdded(7), joystick, "Stick"u8);
            recorder.RecordEvent(Finger(3, 0.25f), SDL_TouchDeviceType.SDL_TOUCH_DEVICE_DIRECT);
            recorder.RecordFrame(TimeSpan.FromMilliseconds(17));
        }

        var recording = InputRecordingReader.Read(path);
        Assert.Equal(-5, recording.RandomSeed);
        Assert.Equal(Description, recording.Description);
        Assert.InRange(recording.StartTime, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);
        Assert.Equal([3u], recording.WindowIds);
        Assert.Equal(2, recording.FrameCount);
        Assert.Equal(TimeSpan.FromMilliseconds(33), recording.Time);
        Assert.Equal(InputRecordingEnd.Exited, recording.EndReason);
        Assert.Equal(["load \"Models/Old crate.glb\""], recording.StartCommands);

        // Not what happened to the computer, such as a display that it got
        var records = ReadAll(recording);
        Assert.Equal(
            [
                InputRecordKind.Window, InputRecordKind.StartCommand, InputRecordKind.Event, InputRecordKind.Event, InputRecordKind.Frame,
                InputRecordKind.MousePosition, InputRecordKind.ClipboardText, InputRecordKind.Event, InputRecordKind.Event, InputRecordKind.Frame,
                InputRecordKind.End
            ],
            records.Select(static record => record.Kind));
        Assert.Equal("load \"Models/Old crate.glb\"", recording.GetText(records[1]));
        var key = recording.GetEvent(records[2]);
        Assert.Equal(SDL_EventType.SDL_EVENT_KEY_DOWN, (SDL_EventType)key.type);
        Assert.Equal(3u, key.key.windowID.Data);
        Assert.Equal('a', key.key.key.Data);
        Assert.Equal("Grüße, 日本", CString.ToString(recording.GetEvent(records[3]).text.text));
        Assert.Equal(TimeSpan.FromMilliseconds(16), records[4].DeltaTime);
        Assert.Equal(new Vector2(1.5f, -2), records[5].MousePosition);
        Assert.Equal("Copied ✓", recording.GetText(records[6]));
        Assert.Equal(7u, recording.GetEvent(records[7]).jdevice.which.Data);
        Assert.Equal(joystick, records[7].Joystick);
        Assert.Equal("Stick", CString.ToString(new CString(recording.GetPointer(records[7].Text))));
        Assert.Equal(0.25f, recording.GetEvent(records[8]).tfinger.x);
        Assert.Equal(SDL_TouchDeviceType.SDL_TOUCH_DEVICE_DIRECT, records[8].TouchDeviceType);
        Assert.Equal(InputRecordingEnd.Exited, records[10].EndReason);
    }

    [Fact]
    public void AnApplicationRecordsNextToItsLogFileAndTheFolderKeepsTheLast10()
    {
        // The project's name is this one's in a test
        var old = Enumerable.Range(1, 12).Select(static day => $"DnaEngine.Tests_2020-01-{day:D2}_00-00-00Z_1.dnainput").ToArray();
        foreach (var name in old)
        {
            File.WriteAllText(Path.Combine(_directory, name), "Old.");
        }

        string path;
        string logPath;
        using (var options = new ApplicationOptions { IsEnabledLogFile = true, LogDirectory = _directory, IsRecordingInput = true, RandomSeed = 3 })
        {
            using var game = new Game(options);
            path = game.InputRecordingPath!;
            logPath = game.LogFilePath!;
        }

        Assert.Equal(Path.ChangeExtension(logPath, ".dnainput"), path);
        var kept = Directory.EnumerateFiles(_directory, "*.dnainput").Select(Path.GetFileName).Order(StringComparer.Ordinal);
        Assert.Equal([.. old[3..], Path.GetFileName(path)], kept);
        Assert.Contains(
            File.ReadAllLines(logPath),
            line => line.EndsWith($" info DnaEngine: Input is recorded to \"{Path.GetFileName(path)}\", for at most 15 minutes.", StringComparison.Ordinal));

        var recording = InputRecordingReader.Read(path);
        Assert.Equal(3, recording.RandomSeed);
        Assert.StartsWith("Application: DnaEngine.Tests ", recording.Description, StringComparison.Ordinal);
        Assert.Equal(InputRecordingEnd.Exited, recording.EndReason);
    }

    [Fact]
    public void AnApplicationWithoutALogFileRecordsInItsFolder()
    {
        using var options = new ApplicationOptions { IsEnabledLogFile = false, LogDirectory = _directory, IsRecordingInput = true };
        using var game = new Game(options);

        Assert.Null(game.LogFilePath);
        Assert.Equal(_directory, Path.GetDirectoryName(game.InputRecordingPath));
        Assert.Matches(@"^DnaEngine\.Tests_\d{4}-\d\d-\d\d_\d\d-\d\d-\d\dZ_\d+\.dnainput$", Path.GetFileName(game.InputRecordingPath));
    }

    [Fact]
    public void AnApplicationGoesOnWithoutARecordingThatCantBeCreated()
    {
        // Such as on a disk that's read-only: here, a folder inside a file
        var notAFolder = Path.Combine(_directory, "File");
        File.WriteAllText(notAFolder, "Not a folder.");
        using var factory = new ListLoggerFactory();
        using var options = new ApplicationOptions
        {
            LoggerFactory = factory,
            IsEnabledLogFile = false,
            LogDirectory = Path.Combine(notAFolder, "Logs"),
            IsRecordingInput = true
        };
        using var game = new Game(options);

        Assert.Null(game.InputRecordingPath);
        Assert.StartsWith("The input recording couldn't be created.", Assert.Single(factory.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public void AnApplicationReplaysWithTheRecordedRandomNumbers()
    {
        string path;
        using (var options = new ApplicationOptions { IsEnabledLogFile = false, LogDirectory = _directory, IsRecordingInput = true, RandomSeed = 3 })
        {
            using var game = new Game(options);
            path = game.InputRecordingPath!;
            Assert.False(game.IsReplayingInput);
            Assert.Equal(3, game.Random.Seed);
        }

        // And it isn't recorded again
        using var replayOptions = new ApplicationOptions { IsEnabledLogFile = false, ReplayInputPath = path, IsRecordingInput = true, RandomSeed = 4 };
        using var replay = new Game(replayOptions);
        Assert.True(replay.IsReplayingInput);
        Assert.Equal(3, replay.Random.Seed);
        Assert.Null(replay.InputRecordingPath);
    }

    [Fact]
    public void AnApplicationDoesntRunWithARecordingThatItCantReplay()
    {
        // Before it starts SDL. It can still be disposed, and it isn't recorded either
        var path = GetPath();
        File.WriteAllText(path, "Not a recording.");
        using var options = new ApplicationOptions { IsEnabledLogFile = false, LogDirectory = _directory, ReplayInputPath = path, IsRecordingInput = true };
        using var game = new Game(options);

        var exception = Assert.Throws<InvalidOperationException>(game.Run);
        Assert.Equal($"The recording of input '{path}' can't be replayed. It isn't a recording of input.", exception.Message);
        Assert.False(game.IsReplayingInput);
        Assert.Null(game.InputRecordingPath);
    }

    [Fact]
    public void ARecordingStopsAfterTheFrameThatReachesItsTime()
    {
        var path = GetPath();
        var stops = new List<InputRecordingEnd>();
        using (var recorder = Create(path, stops.Add, maximumTime: TimeSpan.FromSeconds(1)))
        {
            for (var i = 0; i < 5; i++)
            {
                recorder.RecordEvent(KeyDown(1, 'a'));
                recorder.RecordFrame(TimeSpan.FromSeconds(0.3));
            }

            Assert.False(recorder.IsRecording);
        }

        var recording = InputRecordingReader.Read(path);
        Assert.Equal(4, recording.FrameCount);
        Assert.Equal(InputRecordingEnd.TimeLimit, recording.EndReason);
        Assert.Equal([InputRecordingEnd.TimeLimit], stops);
    }

    [Fact]
    public void ARecordingStopsAfterTheFrameThatReachesItsSize()
    {
        var path = GetPath();
        var stops = new List<InputRecordingEnd>();
        using (var recorder = Create(path, stops.Add, maximumSize: 1000))
        {
            for (var i = 0; i < 100; i++)
            {
                recorder.RecordEvent(KeyDown(1, 'a'));
                recorder.RecordFrame(FrameTime);
            }

            Assert.False(recorder.IsRecording);
        }

        var recording = InputRecordingReader.Read(path);
        Assert.InRange(recording.FrameCount, 2, 99);
        Assert.Equal(InputRecordingEnd.SizeLimit, recording.EndReason);
        Assert.Equal([InputRecordingEnd.SizeLimit], stops);
        Assert.InRange(new FileInfo(path).Length, 1000, 1100);
    }

    [Fact]
    public void ARecordingThatsCutOffHasWhatsBeforeTheCut()
    {
        // As of a run that ended while it wrote
        var path = GetPath();
        using (var recorder = Create(path))
        {
            recorder.RecordWindow(1);
            for (var i = 0; i < 3; i++)
            {
                recorder.RecordEvent(KeyDown(1, 'a'));
                recorder.RecordEvent(Text(1, "ü"));
                recorder.RecordJoystickAdded(JoystickAdded(2), default, "Pad"u8);
                recorder.RecordEvent(Finger(1, 0.5f), SDL_TouchDeviceType.SDL_TOUCH_DEVICE_DIRECT);
                recorder.RecordMousePosition(Vector2.One);
                recorder.RecordClipboardText("Copied");
                recorder.RecordFrame(FrameTime);
            }
        }

        var bytes = File.ReadAllBytes(path);
        var firstRecord = InputRecordingReader.Read(bytes).FirstRecord;
        var frameCount = 0;
        for (var length = 0; length < bytes.Length; length++)
        {
            if (length < firstRecord)
            {
                Assert.Throws<InvalidDataException>(() => InputRecordingReader.Read(bytes.AsSpan(0, length)));
                continue;
            }

            var recording = InputRecordingReader.Read(bytes.AsSpan(0, length));
            Assert.Null(recording.EndReason);
            Assert.InRange(recording.FrameCount, frameCount, frameCount + 1);
            frameCount = recording.FrameCount;
            var position = recording.FirstRecord;
            while (recording.TryRead(ref position, out _))
            {
                Assert.True(position <= length);
            }
        }

        Assert.Equal(3, frameCount);
    }

    [Fact]
    public void OnlyARecordingOfAVersionThatThisOneReplaysCanBeReplayed()
    {
        var path = GetPath();
        Create(path).Dispose();
        var bytes = File.ReadAllBytes(path);
        var exception = Assert.Throws<InvalidDataException>(() => InputRecordingReader.Read("NOTINPUT"u8.ToArray().Concat(bytes[8..]).ToArray()));
        Assert.Equal("It isn't a recording of input.", exception.Message);

        var otherVersion = bytes.ToArray();
        otherVersion[8] = 99;
        exception = Assert.Throws<InvalidDataException>(() => InputRecordingReader.Read(otherVersion));
        Assert.Equal("It's a recording of version 99, and this version of DNA Engine replays versions 1 to 2.", exception.Message);
        otherVersion[8] = 0;
        exception = Assert.Throws<InvalidDataException>(() => InputRecordingReader.Read(otherVersion));
        Assert.Equal("It's a recording of version 0, and this version of DNA Engine replays versions 1 to 2.", exception.Message);

        // What a later version could have
        var firstRecord = InputRecordingReader.Read(bytes).FirstRecord;
        var unknown = bytes.ToArray();
        unknown[firstRecord] = 99;
        exception = Assert.Throws<InvalidDataException>(() => InputRecordingReader.Read(unknown));
        Assert.Equal($"The recording has something unknown at byte {firstRecord}: 99.", exception.Message);
    }

    [Fact]
    public void TheFormatOnlyChangesWithItsVersion()
    {
        // Games commit recordings for their tests, which later versions of the engine replay. So that one of an older format isn't replayed as
        // something else, the format only changes with its version. The committed recording has each kind of record, and an event of each of
        // SDL's structs: SDL 3 keeps them the same, but if one changes, so does the format
        var path = GetPath();
        var joystick = new InputRecordingJoystick(
            IsGamepad: false,
            SDL_JoystickType.SDL_JOYSTICK_TYPE_FLIGHT_STICK,
            Vendor: 0x045E,
            Product: 0x028E,
            AxesCount: 2,
            ButtonsCount: 3,
            HatsCount: 1,
            BallsCount: 0,
            CanRumble: true,
            CanRumbleTriggers: false);
        using (var recorder = Create(path, randomSeed: 42))
        {
            recorder.RecordWindow(3);
            recorder.RecordStartCommand("say \"Grüße ✓\"");
            foreach (var type in EventTypeOfEachStruct)
            {
                recorder.RecordEvent(Event(type));
            }

            recorder.RecordEvent(Text(3, "Grüße, 日本"));
            recorder.RecordEvent(TextEditing(3, "にほ"));
            recorder.RecordEvent(Finger(3, 0.25f), SDL_TouchDeviceType.SDL_TOUCH_DEVICE_DIRECT);
            recorder.RecordJoystickAdded(JoystickAdded(7), joystick, "Stick"u8);
            recorder.RecordEvent(JoystickAdded(8));
            recorder.RecordFrame(TimeSpan.FromMilliseconds(16));
            recorder.RecordJobsFinished(300, [1, 2, 3, 7, 200, 201]);
            recorder.RecordMousePosition(new Vector2(1.5f, -2));
            recorder.RecordClipboardText("Copied ✓");
            recorder.RecordFrame(TimeSpan.FromMilliseconds(17));
        }

        var committedPath = Path.Combine(AppContext.BaseDirectory, "Recordings", CommittedRecordingName);
        var committed = File.Exists(committedPath) ? File.ReadAllBytes(committedPath) : [];
        if (!IsSameRecording(File.ReadAllBytes(path), committed))
        {
            // Of the new version, to commit
            var newPath = Path.Combine(Path.GetTempPath(), CommittedRecordingName);
            File.Copy(path, newPath, overwrite: true);
            Assert.Fail(GetVersion(committed) == InputRecordingFormat.Version
                ? $"The format of version {InputRecordingFormat.Version} changed. Change InputRecordingFormat.Version, so that a recording of the old format isn't replayed as one of the new."
                : $"The committed recording isn't of version {InputRecordingFormat.Version}. Copy {newPath} to src/cs/tests/DnaEngine.Tests/Recordings/{CommittedRecordingName}.");
        }

        // And it's read as it was recorded
        var recording = InputRecordingReader.Read(committed);
        var records = AssertEachKindOfRecord(recording);
        Assert.Equal(
            [
                InputRecordKind.Window, InputRecordKind.StartCommand, InputRecordKind.Frame, InputRecordKind.JobsFinished, InputRecordKind.MousePosition,
                InputRecordKind.ClipboardText, InputRecordKind.Frame, InputRecordKind.End
            ],
            records.Where(static record => record.Kind != InputRecordKind.Event).Select(static record => record.Kind));
        var jobsFinished = Assert.Single(records, static record => record.Kind == InputRecordKind.JobsFinished);
        var jobNumbers = new List<long>();
        recording.GetJobsFinished(jobsFinished, jobNumbers);
        Assert.Equal(300, jobsFinished.JobsScheduledCount);
        Assert.Equal([1L, 2, 3, 7, 200, 201], jobNumbers);
    }

    [Fact]
    public void ARecordingOfTheVersionBeforeIsReadAsItWasRecorded()
    {
        var recording = InputRecordingReader.Read(Path.Combine(AppContext.BaseDirectory, "Recordings", Version1RecordingName));

        Assert.Equal(1, GetVersion(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Recordings", Version1RecordingName))));
        Assert.Equal(
            [
                InputRecordKind.Window, InputRecordKind.StartCommand, InputRecordKind.Frame, InputRecordKind.MousePosition, InputRecordKind.ClipboardText,
                InputRecordKind.Frame, InputRecordKind.End
            ],
            AssertEachKindOfRecord(recording).Where(static record => record.Kind != InputRecordKind.Event).Select(static record => record.Kind));
    }

    [Fact]
    public void AReplayHasTheJobsThatTheRecordedRunLearnedHadFinished()
    {
        var path = GetPath();
        using (var recorder = Create(path))
        {
            recorder.RecordWindow(1);
            recorder.RecordFrame(FrameTime);
            recorder.RecordJobsFinished(3, []);
            recorder.RecordFrame(FrameTime);
            recorder.RecordFrame(FrameTime);
            recorder.RecordJobsFinished(5_000_000_000, [1, 2, 3, 500, 4_999_999_999, 5_000_000_000]);
            recorder.RecordMousePosition(Vector2.One);
        }

        using var replay = new InputReplay(InputRecordingReader.Read(path));
        replay.OnWindowCreated(1);
        var jobNumbers = new List<long> { 99 };

        Assert.Equal((true, 3L), ReplayFrameUntilJobs(replay, jobNumbers));
        Assert.Empty(jobNumbers);
        Assert.Equal((false, 0L), ReplayFrameUntilJobs(replay, jobNumbers));
        Assert.Empty(jobNumbers);
        Assert.Equal((true, 5_000_000_000L), ReplayFrameUntilJobs(replay, jobNumbers));
        Assert.Equal([1L, 2, 3, 500, 4_999_999_999, 5_000_000_000], jobNumbers);
        Assert.Equal(Vector2.One, replay.TakeMousePosition());
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(2, 0)]
    [InlineData(0, 1)]
    public void ARecordingOfJobsThatCantHaveFinishedIsntRead(long scheduledCount, long jobNumber)
    {
        var path = GetPath();
        using (var recorder = Create(path))
        {
            recorder.RecordFrame(FrameTime);
            recorder.RecordJobsFinished(scheduledCount, [jobNumber]);
        }

        var exception = Assert.Throws<InvalidDataException>(() => InputRecordingReader.Read(path));
        Assert.StartsWith("The recording has jobs that can't have finished at byte ", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AReplayHasTheEventsOfEachFrameInItsOwnWindows()
    {
        var path = GetPath();
        using (var recorder = Create(path))
        {
            recorder.RecordWindow(3);
            recorder.RecordWindow(4);
            recorder.RecordEvent(KeyDown(4, 'a'));
            recorder.RecordFrame(TimeSpan.FromMilliseconds(16));
            recorder.RecordEvent(MouseMotion(3, new Vector2(10, 20)));
            recorder.RecordEvent(Text(3, "hé"));
            recorder.RecordFrame(TimeSpan.FromMilliseconds(17));
        }

        // Windows that this run created at the same times
        using var replay = new InputReplay(InputRecordingReader.Read(path));
        replay.OnWindowCreated(10);
        replay.OnWindowCreated(11);
        Assert.True(replay.TryBeginFrame(out var deltaTime));
        Assert.Equal(TimeSpan.FromMilliseconds(16), deltaTime);
        Assert.True(replay.TryTakeEvent(out var e, out _));
        Assert.Equal('a', e.key.key.Data);
        Assert.Equal(11u, e.key.windowID.Data);
        Assert.False(replay.TryTakeEvent(out _, out _));
        replay.EndEvents();
        Assert.Equal(1, replay.PlayedFrameCount);
        Assert.False(replay.IsEnded);

        Assert.True(replay.TryBeginFrame(out deltaTime));
        Assert.Equal(TimeSpan.FromMilliseconds(17), deltaTime);
        Assert.True(replay.TryTakeEvent(out e, out _));
        Assert.Equal(new Vector2(10, 20), new Vector2(e.motion.x, e.motion.y));
        Assert.Equal(10u, e.motion.windowID.Data);
        Assert.True(replay.TryTakeEvent(out e, out _));
        Assert.Equal("hé", CString.ToString(e.text.text));
        Assert.Equal(10u, e.text.windowID.Data);
        Assert.False(replay.TryTakeEvent(out _, out _));
        replay.EndEvents();
        Assert.Equal(2, replay.PlayedFrameCount);
        Assert.Equal(TimeSpan.FromMilliseconds(33), replay.PlayedTime);
        Assert.True(replay.IsEnded);
        Assert.False(replay.TryBeginFrame(out _));
    }

    [Fact]
    public void AReplayOfARunThatEndedInAFrameHasThatFramesEvents()
    {
        // As when an exception in an event's handler ends the application: what it wrote by then
        var path = GetPath();
        InputRecordingReader recording;
        using (var recorder = Create(path))
        {
            recorder.RecordEvent(KeyDown(1, 'a'));
            recorder.RecordFrame(FrameTime);
            recorder.RecordEvent(KeyDown(1, 'b'));
            recorder.Flush();
            recording = InputRecordingReader.Read(path);
        }

        Assert.Null(recording.EndReason);
        Assert.Equal(1, recording.FrameCount);
        using var replay = new InputReplay(recording);
        Assert.True(replay.TryBeginFrame(out var deltaTime));
        Assert.Equal(FrameTime, deltaTime);
        Assert.True(replay.TryTakeEvent(out var e, out _));
        Assert.Equal('a', e.key.key.Data);
        replay.EndEvents();
        Assert.False(replay.IsEnded);

        // Without a time, which the application then has of its own
        Assert.True(replay.TryBeginFrame(out deltaTime));
        Assert.Null(deltaTime);
        Assert.True(replay.TryTakeEvent(out e, out _));
        Assert.Equal('b', e.key.key.Data);
        replay.EndEvents();
        Assert.True(replay.IsEnded);
    }

    [Fact]
    public void AReplayHasWhatTheRunAskedOfTheMouseAndTheClipboardWhenItAsked()
    {
        // In a frame's events, and then in its update
        var path = GetPath();
        using (var recorder = Create(path))
        {
            recorder.RecordEvent(KeyDown(1, 'v'));
            recorder.RecordMousePosition(new Vector2(1, 1));
            recorder.RecordFrame(FrameTime);
            recorder.RecordMousePosition(new Vector2(2, 2));
            recorder.RecordClipboardText("Copied");
            recorder.RecordMousePosition(new Vector2(3, 3));
            recorder.RecordFrame(FrameTime);
            recorder.RecordMousePosition(new Vector2(4, 4));
            recorder.RecordFrame(FrameTime);
            recorder.RecordClipboardText("Copied again");
        }

        using var replay = new InputReplay(InputRecordingReader.Read(path));
        Assert.True(replay.TryBeginFrame(out _));
        Assert.True(replay.TryTakeEvent(out _, out _));
        Assert.Equal(new Vector2(1, 1), replay.TakeMousePosition());
        Assert.False(replay.TryTakeEvent(out _, out _));
        replay.EndEvents();
        Assert.Equal(new Vector2(2, 2), replay.TakeMousePosition());
        Assert.Equal("Copied", replay.TakeClipboardText());
        Assert.Equal(new Vector2(3, 3), replay.TakeMousePosition());

        // What the run didn't ask is what it had the last time
        Assert.Equal(new Vector2(3, 3), replay.TakeMousePosition());
        Assert.Equal("Copied", replay.TakeClipboardText());

        // And what this run doesn't ask is skipped, as it went differently
        Assert.True(replay.TryBeginFrame(out _));
        replay.EndEvents();
        Assert.True(replay.TryBeginFrame(out _));
        replay.EndEvents();
        Assert.Equal(new Vector2(4, 4), replay.TakeMousePosition());
        Assert.Equal("Copied again", replay.TakeClipboardText());
        Assert.True(replay.IsEnded);
    }

    [Fact]
    public void AReplaysGamepadHasTheTriggersOfTheRecordedOne()
    {
        // A replay's gamepad is one of SDL's virtual ones, which has its triggers from a joystick axis's whole range
        for (var value = 0; value <= short.MaxValue; value++)
        {
            var joystickValue = InputReplay.GetJoystickAxisValue(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER, (short)value);
            Assert.Equal(value, InputReplay.GetTriggerValue(joystickValue));
        }

        Assert.Equal(short.MinValue, InputReplay.GetJoystickAxisValue(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER, 0));
        Assert.Equal(-5, InputReplay.GetJoystickAxisValue(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, -5));
    }

    [Fact]
    public void RecordingMakesNoGarbage()
    {
        using var recorder = Create(GetPath());
        var events = CreateFrameEvents();

        var sizes = MeasureGarbage(frameCount => RecordFrames(recorder, events, frameCount));

        Assert.True(sizes[^1] == 0, $"Bytes for each 100 frames: {string.Join(", ", sizes)}");
        Assert.True(recorder.IsRecording);
    }

    [Fact]
    public void ReplayingMakesNoGarbage()
    {
        // With a frame more than are played, so that the replay doesn't end
        var path = GetPath();
        using (var recorder = Create(path))
        {
            RecordFrames(recorder, CreateFrameEvents(), MostFrameCount + 1);
        }

        using var replay = new InputReplay(InputRecordingReader.Read(path));
        replay.OnWindowCreated(2);
        var jobNumbers = new List<long>();

        var sizes = MeasureGarbage(frameCount => ReplayFrames(replay, jobNumbers, frameCount));

        Assert.True(sizes[^1] == 0, $"Bytes for each 100 frames: {string.Join(", ", sizes)}");
        Assert.False(replay.IsEnded);
    }

    private static InputRecorder Create(
        string path,
        Action<InputRecordingEnd>? stopped = null,
        long maximumSize = InputRecordingFormat.MaximumSize,
        TimeSpan? maximumTime = null,
        long randomSeed = 1)
    {
        return InputRecorder.Create(path, randomSeed, Description, stopped, maximumSize, maximumTime);
    }

    private static List<InputRecord> ReadAll(InputRecordingReader recording)
    {
        var records = new List<InputRecord>();
        var position = recording.FirstRecord;
        while (recording.TryRead(ref position, out var record))
        {
            records.Add(record);
        }

        return records;
    }

    private static List<InputRecord> AssertEachKindOfRecord(InputRecordingReader recording)
    {
        Assert.Equal(42, recording.RandomSeed);
        Assert.Equal(Description, recording.Description);
        Assert.Equal(TimeSpan.FromMilliseconds(33), recording.Time);
        Assert.Equal(["say \"Grüße ✓\""], recording.StartCommands);
        var records = ReadAll(recording);
        Assert.Equal(
            [
                .. EventTypeOfEachStruct,
                SDL_EventType.SDL_EVENT_TEXT_INPUT,
                SDL_EventType.SDL_EVENT_TEXT_EDITING,
                SDL_EventType.SDL_EVENT_FINGER_DOWN,
                SDL_EventType.SDL_EVENT_JOYSTICK_ADDED,
                SDL_EventType.SDL_EVENT_JOYSTICK_ADDED
            ],
            records.Where(static record => record.Kind == InputRecordKind.Event).Select(static record => record.EventType));
        return records;
    }

    // But for when they started, which is after the magic, the version and the seed
    private static bool IsSameRecording(ReadOnlySpan<byte> recorded, ReadOnlySpan<byte> committed)
    {
        var startTimePosition = InputRecordingFormat.Magic.Length + sizeof(int) + sizeof(long);
        var startTimeEnd = startTimePosition + sizeof(long);
        return recorded.Length == committed.Length &&
               recorded[..startTimePosition].SequenceEqual(committed[..startTimePosition]) &&
               recorded[startTimeEnd..].SequenceEqual(committed[startTimeEnd..]);
    }

    private static int GetVersion(ReadOnlySpan<byte> recording)
    {
        var position = InputRecordingFormat.Magic.Length;
        return recording.Length < position + sizeof(int) ? 0 : BinaryPrimitives.ReadInt32LittleEndian(recording[position..]);
    }

    // .NET makes garbage of its own: the first times, and when it compiles again what runs often, which can be in any frame. That's over at some
    // point, and garbage of each frame isn't: frames make none if 100 of them make none after that
    private static List<long> MeasureGarbage(Action<int> runFrames)
    {
        runFrames(1000);
        var sizes = new List<long>(MeasurementCount);
        do
        {
            var start = GC.GetAllocatedBytesForCurrentThread();
            runFrames(100);
            sizes.Add(GC.GetAllocatedBytesForCurrentThread() - start);
        }
        while (sizes[^1] != 0 && sizes.Count < MeasurementCount);

        return sizes;
    }

    private static void RecordFrames(
        InputRecorder recorder,
        SDL_Event[] events,
        int frameCount)
    {
        for (var i = 0; i < frameCount; i++)
        {
            recorder.RecordWindow(1);
            foreach (var e in events)
            {
                recorder.RecordEvent(e, SDL_TouchDeviceType.SDL_TOUCH_DEVICE_DIRECT);
            }

            recorder.RecordFrame(FrameTime);
            recorder.RecordJobsFinished(i + 3, [i + 1, i + 3]);
            recorder.RecordMousePosition(new Vector2(i, i));
            recorder.RecordClipboardText("Copied");
        }
    }

    private static void ReplayFrames(
        InputReplay replay,
        List<long> jobNumbers,
        int frameCount)
    {
        for (var i = 0; i < frameCount; i++)
        {
            Assert.True(replay.TryBeginFrame(out _));
            while (replay.TryTakeEvent(out _, out _))
            {
            }

            replay.EndEvents();
            Assert.True(replay.TryTakeJobsFinished(jobNumbers, out _));
            _ = replay.TakeMousePosition();
        }
    }

    private static (bool IsRecorded, long ScheduledCount) ReplayFrameUntilJobs(InputReplay replay, List<long> jobNumbers)
    {
        Assert.True(replay.TryBeginFrame(out _));
        while (replay.TryTakeEvent(out _, out _))
        {
        }

        replay.EndEvents();
        var isRecorded = replay.TryTakeJobsFinished(jobNumbers, out var scheduledCount);
        return (isRecorded, scheduledCount);
    }

    private SDL_Event[] CreateFrameEvents()
    {
        return [KeyDown(1, 'a'), MouseMotion(1, new Vector2(5, 6)), Text(1, "ü"), Finger(1, 0.5f)];
    }

    private string GetPath()
    {
        return Path.Combine(_directory, $"{Guid.NewGuid():N}.dnainput");
    }

    private static SDL_Event KeyDown(uint windowId, uint key)
    {
        var e = default(SDL_Event);
        e.key.type = SDL_EventType.SDL_EVENT_KEY_DOWN;
        e.key.windowID.Data = windowId;
        e.key.key.Data = key;
        e.key.down = true;
        return e;
    }

    private SDL_Event Text(uint windowId, string text)
    {
        var textPointer = Marshal.StringToCoTaskMemUTF8(text);
        _texts.Add(textPointer);
        var e = default(SDL_Event);
        e.text.type = SDL_EventType.SDL_EVENT_TEXT_INPUT;
        e.text.windowID.Data = windowId;
        e.text.text = new CString((byte*)textPointer);
        return e;
    }

    private SDL_Event TextEditing(uint windowId, string text)
    {
        var textPointer = Marshal.StringToCoTaskMemUTF8(text);
        _texts.Add(textPointer);
        var e = default(SDL_Event);
        e.edit.type = SDL_EventType.SDL_EVENT_TEXT_EDITING;
        e.edit.windowID.Data = windowId;
        e.edit.text = new CString((byte*)textPointer);
        return e;
    }

    private static SDL_Event MouseMotion(uint windowId, Vector2 position)
    {
        var e = default(SDL_Event);
        e.motion.type = SDL_EventType.SDL_EVENT_MOUSE_MOTION;
        e.motion.windowID.Data = windowId;
        e.motion.x = position.X;
        e.motion.y = position.Y;
        return e;
    }

    private static SDL_Event Finger(uint windowId, float x)
    {
        var e = default(SDL_Event);
        e.tfinger.type = SDL_EventType.SDL_EVENT_FINGER_DOWN;
        e.tfinger.windowID.Data = windowId;
        e.tfinger.touchID.Data = 1;
        e.tfinger.fingerID.Data = 1;
        e.tfinger.x = x;
        return e;
    }

    private static SDL_Event JoystickAdded(uint joystickId)
    {
        var e = default(SDL_Event);
        e.jdevice.type = SDL_EventType.SDL_EVENT_JOYSTICK_ADDED;
        e.jdevice.which.Data = joystickId;
        return e;
    }

    private static SDL_Event Event(SDL_EventType type)
    {
        var e = default(SDL_Event);
        e.type = (uint)type;
        return e;
    }

    private static SDL_Event DisplayAdded()
    {
        var e = default(SDL_Event);
        e.display.type = SDL_EventType.SDL_EVENT_DISPLAY_ADDED;
        return e;
    }

    private sealed class Game(ApplicationOptions options) : Application(options);
}
