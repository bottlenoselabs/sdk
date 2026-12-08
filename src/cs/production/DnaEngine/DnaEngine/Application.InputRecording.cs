// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Globalization;

namespace bottlenoselabs.DnaEngine;

// What the player does, recorded for a replay, and the replay of it
public abstract unsafe partial class Application
{
    // A replay that's later than this doesn't draw, so that it catches up with the recording
    private static readonly TimeSpan ReplayLatenessWithoutDrawing = TimeSpan.FromMilliseconds(50);

    // A replay that's later than this goes on from where it is, as the application is slower than it was in the recording
    private static readonly TimeSpan ReplayLatenessToForget = TimeSpan.FromMilliseconds(500);

    private readonly InputRecorder? _inputRecorder;
    private readonly string? _inputReplayError;
    private InputReplay? _inputReplay;
    private long _replayStartTimestamp;

    /// <summary>
    ///     Gets the random numbers for the application's own logic, such as for what enemies do. Its seed is different in each run, unless
    ///     <see cref="ApplicationOptions.RandomSeed" /> has one. A replay of input has the recorded run's, so that the replay goes as the run did
    ///     (see <see cref="ApplicationOptions.IsRecordingInput" />), and a test the same one each time.
    /// </summary>
    public RandomNumbers Random { get; }

    /// <summary>
    ///     Gets the full path of the file that the player's input is recorded to, or <c>null</c> if it isn't. See
    ///     <see cref="ApplicationOptions.IsRecordingInput" />. It's next to the log file.
    /// </summary>
    public string? InputRecordingPath => _inputRecorder?.FilePath;

    /// <summary>
    ///     Gets a value indicating whether the application replays a recording of input: see <see cref="ApplicationOptions.ReplayInputPath" />.
    ///     Games can use it to leave the saved games and settings of whoever watches the replay alone. It's <c>false</c> after the recording ends.
    /// </summary>
    public bool IsReplayingInput => _inputReplay != null;

    internal InputRecorder? InputRecorder => _inputRecorder;

    internal InputReplay? InputReplay => _inputReplay;

    internal void OnWindowCreated(uint windowId)
    {
        _inputRecorder?.RecordWindow(windowId);
        _inputReplay?.OnWindowCreated(windowId);
    }

    // A frame of a replay. A test gives the time of a frame after the recording's last one, and the usual loop its own
    internal bool TickReplay(TimeSpan deltaTimeAfterRecording, bool isAtRecordedPace = false)
    {
        var replay = _inputReplay!;
        if (!replay.TryBeginFrame(out var recordedDeltaTime))
        {
            EndReplay();
            return Tick(deltaTimeAfterRecording);
        }

        // Of a run that ended in the middle of its last frame, such as because of an exception
        var deltaTime = recordedDeltaTime ?? deltaTimeAfterRecording;
        var isDrawing = !isAtRecordedPace || WaitForReplayedFrame(replay, deltaTime);
        PollEventsDuringReplay();
        if (_inputReplay == null)
        {
            // Whoever watches it closed the application
            return Update(deltaTime, isDrawing);
        }

        while (replay.TryTakeEvent(out var e, out var touchDeviceType))
        {
            // So that SDL_GetModState says what it said
            if ((SDL_EventType)e.type is SDL_EventType.SDL_EVENT_KEY_DOWN or SDL_EventType.SDL_EVENT_KEY_UP)
            {
                SDL_SetModState(e.key.mod);
            }

            HandleEvent(e, touchDeviceType);
        }

        replay.EndEvents();
        var isDrawn = Update(deltaTime, isDrawing);
        if (replay.IsEnded && _inputReplay == replay)
        {
            EndReplay();
        }

        return isDrawn;
    }

    // Opened when the application is created, so that it has the recorded random numbers from the start. An application that's created
    // stays one that can be disposed
    private static InputReplay? TryOpenInputReplay(string path, out string? error)
    {
        try
        {
            error = null;
            return new InputReplay(InputRecordingReader.Read(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            error = $"The recording of input '{path}' can't be replayed. {e.Message}";
            return null;
        }
    }

    // Next to the log file, with its name. The folder keeps as many as it keeps log files
    private InputRecorder? TryCreateInputRecorder(
        ApplicationOptions options,
        string? company,
        string? version,
        long randomSeed,
        out string? error)
    {
        var name = ToFileName(_product);
        var description = GetLogHeader(_product, version);
        error = null;
        try
        {
            if (_logFile != null)
            {
                var path = Path.ChangeExtension(_logFile.FilePath, InputRecordingFormat.Extension);
                LogFile.DeleteOldest(Path.GetDirectoryName(path)!, name + "_", InputRecordingFormat.Extension, LogFile.DefaultMaximumFileCount - 1);
                return InputRecorder.Create(path, randomSeed, description, OnInputRecordingStopped);
            }

            var directory = GetLogDirectory(options, company, name) ?? throw new IOException("There's no folder for the user's files.");
            var handle = LogFile.CreateRunFile(directory, name, InputRecordingFormat.Extension, LogFile.DefaultMaximumFileCount, out var runPath);
            return InputRecorder.Create(handle, runPath, randomSeed, description, OnInputRecordingStopped);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error = e.Message;
            return null;
        }
    }

    // What the log file says about the recording or the replay, after it has its header
    private void WriteInputRecordingToLogFile()
    {
        if (_inputRecorder != null)
        {
            WriteToLogFile(string.Create(
                CultureInfo.InvariantCulture,
                $"Input is recorded to \"{Path.GetFileName(_inputRecorder.FilePath)}\", for at most {InputRecordingFormat.MaximumTime.TotalMinutes:0} minutes."));
        }

        if (_inputReplay == null)
        {
            return;
        }

        var recording = _inputReplay.Recording;
        var recordedApplication = recording.Description.Split('\n')[0];
        WriteToLogFile(string.Create(
            CultureInfo.InvariantCulture,
            $"Input is replayed from a recording of {recording.FrameCount} frames and {recording.Time.TotalSeconds:0.##} s, made {recording.StartTime:yyyy-MM-dd HH:mm:ss} UTC. {recordedApplication}"));
        var application = GetLogHeader(_product, _version).Split('\n')[0];
        if (recordedApplication != application)
        {
            LogReplayOfOtherApplication(Logger, recordedApplication, application);
        }
    }

    private void OnInputRecordingStopped(InputRecordingEnd reason)
    {
        WriteToLogFile(reason == InputRecordingEnd.TimeLimit
            ? string.Create(CultureInfo.InvariantCulture, $"The input recording stopped after {InputRecordingFormat.MaximumTime.TotalMinutes:0} minutes.")
            : string.Create(CultureInfo.InvariantCulture, $"The input recording stopped at {InputRecordingFormat.MaximumSize / (1024 * 1024)} MB."));
    }

    // Before the application's own code, so that the recording has the event of an exception that ends it. Returns a joystick to close after
    // the application opened it too, so that it's opened only once
    private SDL_Joystick* RecordEvent(in SDL_Event e)
    {
        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_JOYSTICK_ADDED:
                return RecordJoystickAdded(e);
            case SDL_EventType.SDL_EVENT_FINGER_DOWN or
                SDL_EventType.SDL_EVENT_FINGER_UP or
                SDL_EventType.SDL_EVENT_FINGER_MOTION or
                SDL_EventType.SDL_EVENT_FINGER_CANCELED:
                _inputRecorder!.RecordEvent(e, SDL_GetTouchDeviceType(e.tfinger.touchID));
                return null;
            default:
                _inputRecorder!.RecordEvent(e);
                return null;
        }
    }

    // What it's like, so that a replay can connect one like it
    private SDL_Joystick* RecordJoystickAdded(in SDL_Event e)
    {
        var id = e.jdevice.which;
        var handle = SDL_OpenJoystick(id);
        var properties = handle == null ? default : SDL_GetJoystickProperties(handle);
        var joystick = new InputRecordingJoystick(
            SDL_IsGamepad(id),
            SDL_GetJoystickTypeForID(id),
            SDL_GetJoystickVendorForID(id),
            SDL_GetJoystickProductForID(id),
            handle == null ? 0 : Math.Max(SDL_GetNumJoystickAxes(handle), 0),
            handle == null ? 0 : Math.Max(SDL_GetNumJoystickButtons(handle), 0),
            handle == null ? 0 : Math.Max(SDL_GetNumJoystickHats(handle), 0),
            handle == null ? 0 : Math.Max(SDL_GetNumJoystickBalls(handle), 0),
            handle != null && SDL_GetBooleanProperty(properties, SDL_PROP_JOYSTICK_CAP_RUMBLE_BOOLEAN, default_value: false),
            handle != null && SDL_GetBooleanProperty(properties, SDL_PROP_JOYSTICK_CAP_TRIGGER_RUMBLE_BOOLEAN, default_value: false));
        var name = (byte*)(IntPtr)SDL_GetJoystickNameForID(id);
        _inputRecorder!.RecordJoystickAdded(e, joystick, name == null ? default : MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name));
        return handle;
    }

    // What happens to the computer itself, such as to its displays, is still the application's. Its input isn't, as the recording's is
    private void PollEventsDuringReplay()
    {
        SDL_Event e;
        while (SDL_PollEvent(&e))
        {
            var type = (SDL_EventType)e.type;
            if (_inputReplay == null || !InputRecordingFormat.IsOfPlayer(type))
            {
                HandleEvent(e);
            }
            else if (!IsTesting && type is SDL_EventType.SDL_EVENT_QUIT or SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED)
            {
                // Whoever watches it can always close the application, and then it's theirs
                EndReplay();
                HandleEvent(e);
            }
        }
    }

    // At the recording's pace: it waits for a frame that's early, and doesn't draw one that's late. Returns whether to draw
    private bool WaitForReplayedFrame(InputReplay replay, TimeSpan deltaTime)
    {
        if (replay.PlayedFrameCount == 0)
        {
            _replayStartTimestamp = Stopwatch.GetTimestamp();
        }

        var recordedTime = replay.PlayedTime + deltaTime;
        var lateness = Stopwatch.GetElapsedTime(_replayStartTimestamp) - recordedTime;
        if (lateness < TimeSpan.Zero)
        {
            SDL_DelayPrecise((ulong)(-lateness).Ticks * 100);
            return true;
        }

        if (lateness > ReplayLatenessToForget)
        {
            _replayStartTimestamp += (long)(lateness.TotalSeconds * Stopwatch.Frequency);
            return true;
        }

        return lateness < ReplayLatenessWithoutDrawing;
    }

    // From now on the application is of whoever runs it: the recording's joysticks and gamepads are disconnected, and the computer's own ones
    // are connected, as are its keyboards and mice
    private void EndReplay()
    {
        var replay = _inputReplay;
        if (replay == null)
        {
            return;
        }

        _inputReplay = null;
        WriteToLogFile(string.Create(
            CultureInfo.InvariantCulture,
            $"The replay ended after {replay.PlayedFrameCount} frames and {replay.PlayedTime.TotalSeconds:0.##} s."));
        replay.Dispose();
        ConnectDevicesOfComputer();
        foreach (var window in WindowsById.Values)
        {
            if (window.IsRelativeMouseMode && !IsHidden)
            {
                _ = SDL_SetWindowRelativeMouseMode(window.HandleTyped, true);
            }
        }
    }

    // As SDL sends them when the application starts
    private static void ConnectDevicesOfComputer()
    {
        int count;
        var keyboards = SDL_GetKeyboards(&count);
        for (var i = 0; keyboards != null && i < count; i++)
        {
            var e = default(SDL_Event);
            e.kdevice.type = SDL_EventType.SDL_EVENT_KEYBOARD_ADDED;
            e.kdevice.which = keyboards[i];
            _ = SDL_PushEvent(&e);
        }

        SDL_free(keyboards);
        var mice = SDL_GetMice(&count);
        for (var i = 0; mice != null && i < count; i++)
        {
            var e = default(SDL_Event);
            e.mdevice.type = SDL_EventType.SDL_EVENT_MOUSE_ADDED;
            e.mdevice.which = mice[i];
            _ = SDL_PushEvent(&e);
        }

        SDL_free(mice);
        var joysticks = SDL_GetJoysticks(&count);
        for (var i = 0; joysticks != null && i < count; i++)
        {
            var e = default(SDL_Event);
            e.jdevice.type = SDL_EventType.SDL_EVENT_JOYSTICK_ADDED;
            e.jdevice.which = joysticks[i];
            _ = SDL_PushEvent(&e);
            if (SDL_IsGamepad(joysticks[i]))
            {
                e.gdevice.type = SDL_EventType.SDL_EVENT_GAMEPAD_ADDED;
                _ = SDL_PushEvent(&e);
            }
        }

        SDL_free(joysticks);
    }

    [LoggerMessage(
        LogEventId.ReplayOfOtherApplication,
        LogLevel.Warning,
        "The recording of input is of another application, or of another version, so the replay can go differently. It's of \"{Recorded}\", and this is \"{Application}\".")]
    private static partial void LogReplayOfOtherApplication(
        ILogger logger,
        string recorded,
        string application);

    [LoggerMessage(LogEventId.InputRecordingFailed, LogLevel.Warning, "The input recording couldn't be created. {Error}")]
    private static partial void LogInputRecordingFailed(ILogger logger, string error);
}
