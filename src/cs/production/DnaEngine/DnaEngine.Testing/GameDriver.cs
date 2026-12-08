// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;

namespace bottlenoselabs.DnaEngine.Testing;

/// <summary>
///     Runs a game for a test or a script: sends it input, steps it frame by frame, and looks at it. The game is a process of its own, and its
///     windows are never shown.
/// </summary>
/// <remarks>
///     <para>
///         The game stands still until it's told to go on, with <see cref="Step(int)" /> or one of the methods that say they step. The same
///         time passes in the game with each frame, however long the frame really takes, so a test goes the same way each time, and faster
///         than someone could play. That's the time in <c>OnUpdate</c> and <c>OnDraw</c>: a clock that the game reads itself isn't changed.
///     </para>
///     <para>
///         Input arrives as events, in the order it was sent, at the start of the next frame. The computer's own mouse and keyboard aren't
///         touched. Functions that ask SDL what's down now, such as <c>SDL_GetKeyboardState</c> and <c>SDL_GetMouseState</c>, don't see it;
///         for gamepads they do.
///     </para>
///     <para>
///         It isn't thread-safe. Tests can run several games at once, each with its own <see cref="GameDriver" />.
///     </para>
/// </remarks>
[PublicAPI]
public sealed class GameDriver : IDisposable
{
    private const int OutputLinesInErrors = 30;

    // Of a replay of input, in one answer, so that a long recording doesn't take longer than the timeout
    private const int ReplayedFramesAtOnce = 600;

    // Far from those of the computer's own mice and keyboards
    private const int FirstDeviceId = 1001;

    private readonly GameProcess _process;
    private readonly NamedPipeServerStream _pipe;
    private readonly BinaryReader _reader;
    private readonly BinaryWriter _writer;
    private readonly TimeSpan _timeout;
    private bool _isExiting;
    private bool _isDisposed;
    private Vector2 _mousePosition;
    private int _lastDeviceId = FirstDeviceId - 1;

    /// <summary>
    ///     Gets the time that passes in the game with each frame.
    /// </summary>
    public TimeSpan FrameTime { get; }

    /// <summary>
    ///     Gets or sets the ID of the window that input is sent to and screenshots are taken of, from <see cref="GetWindows" />. If 0, which
    ///     it is at first: the game's first window.
    /// </summary>
    public int WindowId { get; set; }

    /// <summary>
    ///     Gets or sets the ID of the mouse that input comes from, from <see cref="ConnectMouse" />. If 0, which it is at first: a mouse that the
    ///     system doesn't tell apart from others.
    /// </summary>
    public int MouseId { get; set; }

    /// <summary>
    ///     Gets or sets the ID of the keyboard that input comes from, from <see cref="ConnectKeyboard" />. If 0, which it is at first: a keyboard
    ///     that the system doesn't tell apart from others.
    /// </summary>
    public int KeyboardId { get; set; }

    /// <summary>
    ///     Gets a value indicating whether the game replays a recording of input, from <see cref="GameDriverOptions.ReplayInputPath" />, and
    ///     hasn't reached its end. Each frame that steps has the time and the input of a frame of the recording then, and not
    ///     <see cref="FrameTime" /> and the input that the test sends. See <see cref="Replay" />.
    /// </summary>
    public bool IsReplayingInput { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the game has exited or is about to. It can't be sent anything then.
    /// </summary>
    public bool HasExited => _isExiting || _isDisposed || _process.HasExited;

    /// <summary>
    ///     Gets the lines that the game has written to the console so far, such as its log.
    /// </summary>
    public ImmutableArray<string> Output => _process.Output;

    private GameDriver(
        GameProcess process,
        NamedPipeServerStream pipe,
        GameDriverOptions options)
    {
        _process = process;
        _pipe = pipe;
        _reader = new BinaryReader(pipe);
        // Buffered, so a command goes in one piece
        _writer = new BinaryWriter(new BufferedStream(pipe));
        _timeout = options.Timeout;
        FrameTime = options.FrameTime;
        IsReplayingInput = options.ReplayInputPath != null;
    }

    /// <summary>
    ///     Starts a game, and waits until it has loaded: until its <c>OnStart</c> is done.
    /// </summary>
    /// <param name="filePath">The game's executable, or its .dll.</param>
    /// <param name="options">The parameters to start it with. If <c>null</c>, sensible defaults are used.</param>
    /// <returns>The driver. Dispose it to stop the game.</returns>
    /// <exception cref="InvalidOperationException">The game exited instead of starting.</exception>
    /// <exception cref="TimeoutException">The game took too long to start.</exception>
    public static GameDriver Start(string filePath, GameDriverOptions? options = null)
    {
        options ??= new GameDriverOptions();

        // Short, because it's part of a path that can't be long on macOS
        var pipeName = $"sdl-{Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)[..16]}";
        var pipe = new NamedPipeServerStream(
            pipeName,
            PipeDirection.InOut,
            maxNumberOfServerInstances: 1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        GameProcess process;
        try
        {
            process = GameProcess.Start(filePath, options, pipeName);
        }
        catch
        {
            pipe.Dispose();
            throw;
        }

        var driver = new GameDriver(process, pipe, options);
        try
        {
            driver.Connect();
            return driver;
        }
        catch
        {
            driver.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Builds a game's project, and starts it. For scripts; tests are faster with a reference to the game's project, which builds it with
    ///     them.
    /// </summary>
    /// <param name="projectPath">The project file, or its folder.</param>
    /// <param name="options">The parameters to start the game with. If <c>null</c>, sensible defaults are used.</param>
    /// <param name="configuration">The configuration to build.</param>
    /// <returns>The driver. Dispose it to stop the game.</returns>
    /// <exception cref="InvalidOperationException">The project can't be built, or the game exited instead of starting.</exception>
    /// <exception cref="TimeoutException">The game took too long to start.</exception>
    public static GameDriver StartProject(
        string projectPath,
        GameDriverOptions? options = null,
        string configuration = "Debug")
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in (string[])
                 ["build", projectPath, "--nologo", "--configuration", configuration, "-target:Build", "-getProperty:TargetPath"])
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var build = Process.Start(startInfo)!;
        // Both at once: the build would wait if one of them was full
        var errors = build.StandardError.ReadToEndAsync();
        var output = build.StandardOutput.ReadToEnd().Trim();
        var errorOutput = errors.GetAwaiter().GetResult().Trim();
        build.WaitForExit();
        return build.ExitCode == 0
            ? Start(output, options)
            : throw new InvalidOperationException($"Building {projectPath} failed:\n{output}\n{errorOutput}");
    }

    /// <summary>
    ///     Stops the game, as if someone quit it, and waits until it has exited. If it takes too long, its process is ended.
    /// </summary>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        try
        {
            // Closes the pipe too, and then the game exits
            _writer.Dispose();
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            // The game is gone already, or never connected
        }

        _reader.Dispose();
        _pipe.Dispose();
        if (!_process.WaitForExit(TimeSpan.FromSeconds(10)))
        {
            _process.Kill();
        }

        _process.Dispose();
    }

    /// <summary>
    ///     Lets the game go on for a number of frames.
    /// </summary>
    /// <param name="frameCount">The number of frames. It's fewer if the game exits.</param>
    public void Step(int frameCount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameCount);
        Send(
            TestCommand.Step,
            writer =>
            {
                writer.Write(frameCount);
                writer.Write(FrameTime.Ticks);
            },
            reader =>
            {
                _isExiting = reader.ReadBoolean();
                IsReplayingInput = reader.ReadBoolean();
            });
    }

    /// <summary>
    ///     Plays the rest of the recording of input that the game replays, from <see cref="GameDriverOptions.ReplayInputPath" />, as fast as the
    ///     game can: each frame with its time and its input in the recording. After that, the game is the test's, as usual.
    /// </summary>
    /// <returns>The number of frames that it played. It's fewer than the recording has if the game exits, such as when it crashed there.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The game doesn't replay a recording, or it exited while it replayed one, such as with the same exception as in the recording.
    /// </exception>
    public int Replay()
    {
        if (!IsReplayingInput)
        {
            throw new InvalidOperationException("The game doesn't replay a recording of input. See GameDriverOptions.ReplayInputPath.");
        }

        var frameCount = 0;
        while (IsReplayingInput && !_isExiting)
        {
            Send(
                TestCommand.Replay,
                writer =>
                {
                    writer.Write(ReplayedFramesAtOnce);
                    writer.Write(FrameTime.Ticks);
                },
                reader =>
                {
                    _isExiting = reader.ReadBoolean();
                    IsReplayingInput = reader.ReadBoolean();
                    frameCount += reader.ReadInt32();
                });
        }

        return frameCount;
    }

    /// <summary>
    ///     Lets the game go on for an amount of its own time, which usually takes less.
    /// </summary>
    /// <param name="time">The time. It's rounded up to whole frames.</param>
    public void Step(TimeSpan time)
    {
        Step(Math.Max(CountFrames(time), 1));
    }

    /// <summary>
    ///     Steps the game frame by frame, as fast as it can, until something is true. For what the game does in its own time.
    /// </summary>
    /// <param name="condition">What to wait for. It's checked before each frame, and can send the game commands.</param>
    /// <param name="timeout">How much of the game's time it can take.</param>
    /// <exception cref="TimeoutException">It didn't become true in time.</exception>
    public void StepUntil(Func<bool> condition, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var maximumFrameCount = CountFrames(timeout);
        for (var i = 0; !condition(); i++)
        {
            if (i >= maximumFrameCount)
            {
                throw new TimeoutException(WithOutput($"It didn't happen in {timeout.TotalSeconds:0.##} s of the game's time."));
            }

            Step();
        }
    }

    /// <summary>
    ///     Steps the game frame by frame, no faster than someone would play it, until something is true. For what the game waits for in real
    ///     time, such as a file, another process, or a server.
    /// </summary>
    /// <param name="condition">What to wait for. It's checked before each frame, and can send the game commands.</param>
    /// <param name="timeout">How much real time it can take.</param>
    /// <exception cref="TimeoutException">It didn't become true in time.</exception>
    public void WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var start = Stopwatch.GetTimestamp();
        while (!condition())
        {
            if (Stopwatch.GetElapsedTime(start) >= timeout)
            {
                throw new TimeoutException(WithOutput($"It didn't happen in {timeout.TotalSeconds:0.##} s."));
            }

            var frameStart = Stopwatch.GetTimestamp();
            Step();
            var rest = FrameTime - Stopwatch.GetElapsedTime(frameStart);
            if (rest > TimeSpan.Zero)
            {
                Thread.Sleep(rest);
            }
        }
    }

    /// <summary>
    ///     Presses keys one after another, and then releases them, such as Control and S. Steps 2 frames.
    /// </summary>
    /// <param name="keys">The keys.</param>
    public void Press(params ReadOnlySpan<KeyboardKey> keys)
    {
        foreach (var key in keys)
        {
            KeyDown(key);
        }

        Step();
        for (var i = keys.Length - 1; i >= 0; i--)
        {
            KeyUp(keys[i]);
        }

        Step();
    }

    /// <summary>
    ///     Holds a key down, from the next frame.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="isRepeat">Whether it's one of the repeated events that a keyboard sends while the key is held.</param>
    public void KeyDown(KeyboardKey key, bool isRepeat = false)
    {
        SendKey(key, isDown: true, isRepeat);
    }

    /// <summary>
    ///     Releases a key, from the next frame.
    /// </summary>
    /// <param name="key">The key.</param>
    public void KeyUp(KeyboardKey key)
    {
        SendKey(key, isDown: false, isRepeat: false);
    }

    /// <summary>
    ///     Enters text, as a keyboard does besides the keys. Steps a frame.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <exception cref="InvalidOperationException">The game isn't taking text, because no text field has the focus.</exception>
    public void TypeText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        SendInput(TestCommand.Text, WindowId, writer => writer.Write(text));
        Step();
    }

    /// <summary>
    ///     Moves the mouse there and clicks. Steps a frame after moving, and 2 for each click.
    /// </summary>
    /// <param name="x">The distance from the left of the window, in the units of <see cref="GameWindow.Size" />.</param>
    /// <param name="y">The distance from its top.</param>
    /// <param name="button">The button.</param>
    /// <param name="clickCount">How many times, such as 2 for a double click.</param>
    public void Click(
        float x,
        float y,
        MouseButton button = MouseButton.Left,
        int clickCount = 1)
    {
        // What's under the mouse can need a frame to know it
        MoveMouse(x, y);
        Step();
        for (var i = 1; i <= clickCount; i++)
        {
            MouseDown(button, i);
            Step();
            MouseUp(button, i);
            Step();
        }
    }

    /// <summary>
    ///     Moves the mouse there, holds a button down, moves it somewhere else, and releases the button.
    /// </summary>
    /// <param name="from">Where to start, as in <see cref="Click" />.</param>
    /// <param name="to">Where to end.</param>
    /// <param name="button">The button.</param>
    /// <param name="frameCount">How many frames it takes to move there. Steps 3 more.</param>
    public void Drag(
        Vector2 from,
        Vector2 to,
        MouseButton button = MouseButton.Left,
        int frameCount = 10)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameCount);
        MoveMouse(from.X, from.Y);
        Step();
        MouseDown(button);
        Step();
        for (var i = 1; i <= frameCount; i++)
        {
            var position = Vector2.Lerp(from, to, (float)i / frameCount);
            MoveMouse(position.X, position.Y);
            Step();
        }

        MouseUp(button);
        Step();
    }

    /// <summary>
    ///     Moves the mouse, from the next frame.
    /// </summary>
    /// <param name="x">The distance from the left of the window, in the units of <see cref="GameWindow.Size" />.</param>
    /// <param name="y">The distance from its top.</param>
    public void MoveMouse(float x, float y)
    {
        _mousePosition = new Vector2(x, y);
        SendInput(
            TestCommand.MouseMove,
            WindowId,
            writer =>
            {
                writer.Write(MouseId);
                Write(writer, new Vector2(x, y));
            });
    }

    /// <summary>
    ///     Moves the mouse from where it is, from the next frame, such as to look around in a game that holds the mouse.
    /// </summary>
    /// <param name="x">The distance to the right.</param>
    /// <param name="y">The distance down.</param>
    public void MoveMouseBy(float x, float y)
    {
        MoveMouse(_mousePosition.X + x, _mousePosition.Y + y);
    }

    /// <summary>
    ///     Holds a mouse button down, from the next frame.
    /// </summary>
    /// <param name="button">The button.</param>
    /// <param name="click">Which click in a row it is: 2 for the second one of a double click.</param>
    public void MouseDown(MouseButton button = MouseButton.Left, int click = 1)
    {
        SendMouseButton(button, isDown: true, click);
    }

    /// <summary>
    ///     Releases a mouse button, from the next frame.
    /// </summary>
    /// <param name="button">The button.</param>
    /// <param name="click">Which click in a row it is: 2 for the second one of a double click.</param>
    public void MouseUp(MouseButton button = MouseButton.Left, int click = 1)
    {
        SendMouseButton(button, isDown: false, click);
    }

    /// <summary>
    ///     Turns the mouse's wheel, where the mouse is. Steps a frame.
    /// </summary>
    /// <param name="y">How far: positive is away from the user, which usually scrolls up or zooms in.</param>
    /// <param name="x">How far to the right, for a wheel that can.</param>
    public void Scroll(float y, float x = 0)
    {
        SendInput(
            TestCommand.MouseWheel,
            WindowId,
            writer =>
            {
                writer.Write(MouseId);
                Write(writer, new Vector2(x, y));
            });
        Step();
    }

    /// <summary>
    ///     Connects another mouse, for games with a mouse for each player. The game is told at the start of the next frame. Set
    ///     <see cref="MouseId" /> to use it. All of them move the same position.
    /// </summary>
    /// <returns>The mouse's ID.</returns>
    public int ConnectMouse()
    {
        var id = ++_lastDeviceId;
        SendInput(TestCommand.MouseConnection, id, static writer => writer.Write(true));
        return id;
    }

    /// <summary>
    ///     Disconnects a mouse. The game is told at the start of the next frame.
    /// </summary>
    /// <param name="mouseId">The mouse's ID.</param>
    public void DisconnectMouse(int mouseId)
    {
        SendInput(TestCommand.MouseConnection, mouseId, static writer => writer.Write(false));
    }

    /// <summary>
    ///     Connects another keyboard, for games with a keyboard for each player. The game is told at the start of the next frame. Set
    ///     <see cref="KeyboardId" /> to use it.
    /// </summary>
    /// <returns>The keyboard's ID.</returns>
    public int ConnectKeyboard()
    {
        var id = ++_lastDeviceId;
        SendInput(TestCommand.KeyboardConnection, id, static writer => writer.Write(true));
        return id;
    }

    /// <summary>
    ///     Disconnects a keyboard. The game is told at the start of the next frame.
    /// </summary>
    /// <param name="keyboardId">The keyboard's ID.</param>
    public void DisconnectKeyboard(int keyboardId)
    {
        SendInput(TestCommand.KeyboardConnection, keyboardId, static writer => writer.Write(false));
    }

    /// <summary>
    ///     Drops a file or a folder on the window. Steps a frame.
    /// </summary>
    /// <param name="path">The path. The game gets the full one.</param>
    /// <param name="x">The distance from the left of the window, in the units of <see cref="GameWindow.Size" />.</param>
    /// <param name="y">The distance from its top.</param>
    public void DropFile(
        string path,
        float x = 0,
        float y = 0)
    {
        var fullPath = Path.GetFullPath(path);
        SendInput(
            TestCommand.DropFile,
            WindowId,
            writer =>
            {
                Write(writer, new Vector2(x, y));
                writer.Write(fullPath);
            });
        Step();
    }

    /// <summary>
    ///     Touches the screen and lets go. Steps 2 frames.
    /// </summary>
    /// <param name="x">The distance from the left of the window, in the units of <see cref="GameWindow.Size" />.</param>
    /// <param name="y">The distance from its top.</param>
    public void Tap(float x, float y)
    {
        TouchDown(0, x, y);
        Step();
        TouchUp(0, x, y);
        Step();
    }

    /// <summary>
    ///     Puts a finger on the screen, from the next frame. As with a real one, SDL's first finger is a mouse too, unless the game turned that
    ///     off.
    /// </summary>
    /// <param name="finger">Which finger: any number that isn't on the screen yet.</param>
    /// <param name="x">The distance from the left of the window, in the units of <see cref="GameWindow.Size" />.</param>
    /// <param name="y">The distance from its top.</param>
    public void TouchDown(
        int finger,
        float x,
        float y)
    {
        SendTouch(finger, TestTouchPhase.Down, x, y);
    }

    /// <summary>
    ///     Moves a finger over the screen, from the next frame.
    /// </summary>
    /// <param name="finger">Which finger.</param>
    /// <param name="x">The distance from the left of the window.</param>
    /// <param name="y">The distance from its top.</param>
    public void TouchMove(
        int finger,
        float x,
        float y)
    {
        SendTouch(finger, TestTouchPhase.Move, x, y);
    }

    /// <summary>
    ///     Takes a finger off the screen, from the next frame.
    /// </summary>
    /// <param name="finger">Which finger.</param>
    /// <param name="x">The distance from the left of the window.</param>
    /// <param name="y">The distance from its top.</param>
    public void TouchUp(
        int finger,
        float x,
        float y)
    {
        SendTouch(finger, TestTouchPhase.Up, x, y);
    }

    /// <summary>
    ///     Ends a finger's touch as if the system took it away, such as for a gesture of its own, from the next frame.
    /// </summary>
    /// <param name="finger">Which finger.</param>
    /// <param name="x">The distance from the left of the window.</param>
    /// <param name="y">The distance from its top.</param>
    public void TouchCancel(
        int finger,
        float x,
        float y)
    {
        SendTouch(finger, TestTouchPhase.Cancel, x, y);
    }

    /// <summary>
    ///     Connects a gamepad. The game is told at the start of the next frame.
    /// </summary>
    /// <returns>The gamepad.</returns>
    public GameGamepad ConnectGamepad()
    {
        var id = 0;
        Send(TestCommand.ConnectGamepad, static _ => { }, reader => id = reader.ReadInt32());
        return new GameGamepad(this, id);
    }

    /// <summary>
    ///     Connects a joystick that isn't a gamepad. It can't have balls. The game is told at the start of the next frame.
    /// </summary>
    /// <param name="axesCount">The number of axes.</param>
    /// <param name="buttonsCount">The number of buttons.</param>
    /// <param name="hatsCount">The number of hats.</param>
    /// <returns>The joystick.</returns>
    public GameJoystick ConnectJoystick(
        int axesCount,
        int buttonsCount,
        int hatsCount = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(axesCount);
        ArgumentOutOfRangeException.ThrowIfNegative(buttonsCount);
        ArgumentOutOfRangeException.ThrowIfNegative(hatsCount);
        var id = 0;
        Send(
            TestCommand.ConnectJoystick,
            writer =>
            {
                writer.Write(axesCount);
                writer.Write(buttonsCount);
                writer.Write(hatsCount);
            },
            reader => id = reader.ReadInt32());
        return new GameJoystick(this, id);
    }

    /// <summary>
    ///     Moves a pen, in the next frame. It touches the window while its <see cref="PenAxis.Pressure" /> is above 0. It isn't a mouse too, as a
    ///     real one is.
    /// </summary>
    /// <param name="x">The distance from the left of the window, in the units of <see cref="GameWindow.Size" />.</param>
    /// <param name="y">The distance from its top.</param>
    public void MovePen(float x, float y)
    {
        SendInput(TestCommand.PenMove, WindowId, writer => Write(writer, new Vector2(x, y)));
    }

    /// <summary>
    ///     Changes what a pen measures, such as how hard it's pressed, from the next frame. It stays so.
    /// </summary>
    /// <param name="axis">What changes.</param>
    /// <param name="value">The value. See <see cref="PenAxis" />.</param>
    public void SetPenAxis(PenAxis axis, float value)
    {
        SendInput(
            TestCommand.PenAxis,
            WindowId,
            writer =>
            {
                writer.Write((byte)axis);
                writer.Write(value);
            });
    }

    /// <summary>
    ///     Connects a camera to the game, which has none without this. It's there at once, but the game may only look for cameras at its start.
    /// </summary>
    /// <returns>The camera.</returns>
    public GameCamera ConnectCamera()
    {
        var id = 0;
        Send(TestCommand.ConnectCamera, static _ => { }, reader => id = reader.ReadInt32());
        return new GameCamera(this, id);
    }

    /// <summary>
    ///     Gets what the game copied, or what <see cref="SetClipboardText" /> set. The game has its own clipboard, not the computer's.
    /// </summary>
    /// <returns>The text, or an empty string if there's none.</returns>
    public string GetClipboardText()
    {
        var text = string.Empty;
        Send(TestCommand.GetClipboard, static _ => { }, reader => text = reader.ReadString());
        return text;
    }

    /// <summary>
    ///     Copies a text, for the game to paste.
    /// </summary>
    /// <param name="text">The text.</param>
    public void SetClipboardText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Send(TestCommand.SetClipboard, writer => writer.Write(text), static _ => { });
    }

    /// <summary>
    ///     Gets the game's windows, the first one first. Windows that weren't made with <see cref="Application.CreateWindow" /> aren't there.
    /// </summary>
    /// <returns>The windows.</returns>
    public ImmutableArray<GameWindow> GetWindows()
    {
        ImmutableArray<GameWindow> windows = [];
        Send(
            TestCommand.GetWindows,
            static _ => { },
            reader =>
            {
                var builder = ImmutableArray.CreateBuilder<GameWindow>();
                var count = reader.ReadInt32();
                for (var i = 0; i < count; i++)
                {
                    builder.Add(new GameWindow(reader.ReadInt32(), reader.ReadString(), ReadSize(reader), ReadSize(reader)));
                }

                windows = builder.ToImmutable();
            });
        return windows;
    }

    /// <summary>
    ///     Changes the size of the window, as if someone dragged its edge. The game is told at the start of the next frame.
    /// </summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    public void ResizeWindow(int width, int height)
    {
        SendInput(
            TestCommand.ResizeWindow,
            WindowId,
            writer =>
            {
                writer.Write(width);
                writer.Write(height);
            });
    }

    /// <summary>
    ///     Clicks the window's close button. A game with no other window usually exits, and then this waits for that.
    /// </summary>
    public void CloseWindow()
    {
        SendInput(TestCommand.CloseWindow, WindowId, static _ => { });
        Step();
    }

    /// <summary>
    ///     Takes a screenshot of the last frame the game drew. It has only what the game draws, not the window's title bar or other windows.
    /// </summary>
    /// <returns>The image, with the size of <see cref="GameWindow.SizeInPixels" />.</returns>
    /// <exception cref="InvalidOperationException">The game hasn't drawn a frame yet.</exception>
    public GameImage TakeScreenshot()
    {
        GameImage image = null!;
        Send(
            TestCommand.Screenshot,
            writer => writer.Write(WindowId),
            reader =>
            {
                var width = reader.ReadInt32();
                var height = reader.ReadInt32();
                var pixels = new byte[width * height * 4];
                reader.BaseStream.ReadExactly(pixels);
                image = new GameImage(width, height, pixels);
            });
        return image;
    }

    /// <summary>
    ///     Runs one of the game's commands: one that it declares with <c>[DeveloperCommand]</c> or <c>[GameCommand]</c>, or adds to
    ///     <c>Application.Commands</c> itself. It doesn't step, and the game doesn't log it.
    /// </summary>
    /// <param name="name">The command's name.</param>
    /// <param name="arguments">The command's arguments, each as it would be typed, without quotes.</param>
    /// <returns>The command's output.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The game doesn't have the command, an argument is wrong, or the command can't be done now. The message says which.
    /// </exception>
    public string SendCommand(string name, params ReadOnlySpan<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(name);
        var values = arguments.ToArray();
        foreach (var value in values)
        {
            ArgumentNullException.ThrowIfNull(value, nameof(arguments));
        }

        var output = string.Empty;
        Send(
            TestCommand.Command,
            writer =>
            {
                writer.Write(name);
                writer.Write(values.Length);
                foreach (var value in values)
                {
                    writer.Write(value);
                }
            },
            reader => output = reader.ReadString());
        return output;
    }

    /// <summary>
    ///     Waits until a game that's exiting has exited. It doesn't make it exit: close its window first, or whatever else ends it.
    /// </summary>
    /// <returns>The process's exit code.</returns>
    /// <exception cref="InvalidOperationException">The game isn't exiting.</exception>
    /// <exception cref="TimeoutException">It took too long.</exception>
    public int WaitForExit()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (!HasExited)
        {
            throw new InvalidOperationException("The game isn't exiting.");
        }

        if (!_process.WaitForExit(_timeout))
        {
            _process.Kill();
            throw new TimeoutException(WithOutput($"The game was exiting, but didn't finish in {_timeout.TotalSeconds:0.##} s."));
        }

        return _process.ExitCode;
    }

    internal void Send(
        TestCommand command,
        Action<BinaryWriter> write,
        Action<BinaryReader> readAnswer)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (_isExiting)
        {
            throw Exited("The game has exited");
        }

        string? error = null;
        Receive(
            reader =>
            {
                _writer.Write((byte)command);
                write(_writer);
                _writer.Flush();
                if (reader.ReadBoolean())
                {
                    readAnswer(reader);
                }
                else
                {
                    error = reader.ReadString();
                }
            },
            "The game exited instead of answering");
        if (error != null)
        {
            throw new InvalidOperationException(error);
        }
    }

    internal void SendInput(
        TestCommand command,
        int id,
        Action<BinaryWriter> write)
    {
        Send(
            command,
            writer =>
            {
                writer.Write(id);
                write(writer);
            },
            static _ => { });
    }

    private void SendKey(
        KeyboardKey key,
        bool isDown,
        bool isRepeat)
    {
        SendInput(
            TestCommand.Key,
            WindowId,
            writer =>
            {
                writer.Write(KeyboardId);
                writer.Write((uint)key);
                writer.Write(isDown);
                writer.Write(isRepeat);
            });
    }

    private void SendMouseButton(
        MouseButton button,
        bool isDown,
        int click)
    {
        if (button == MouseButton.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(button));
        }

        SendInput(
            TestCommand.MouseButton,
            WindowId,
            writer =>
            {
                writer.Write(MouseId);
                writer.Write((byte)button);
                writer.Write(isDown);
                writer.Write((byte)click);
            });
    }

    private void SendTouch(
        int finger,
        TestTouchPhase phase,
        float x,
        float y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(finger);
        SendInput(
            TestCommand.Touch,
            WindowId,
            writer =>
            {
                writer.Write(finger);
                writer.Write((byte)phase);
                Write(writer, new Vector2(x, y));
            });
    }

    private void Connect()
    {
        using var timeout = new CancellationTokenSource(_timeout);
        var connected = _pipe.WaitForConnectionAsync(timeout.Token);
        try
        {
            // Nothing connects when the game doesn't get that far
            while (!connected.Wait(TimeSpan.FromMilliseconds(50), CancellationToken.None))
            {
                if (_process.HasExited)
                {
                    throw Exited("The game exited before it ran its Application");
                }
            }
        }
        catch (AggregateException e) when (e.InnerException is OperationCanceledException)
        {
            _process.Kill();
            throw new TimeoutException(WithOutput(
                $"The game didn't run its Application in {_timeout.TotalSeconds:0.##} s, or its version of DNA Engine can't be tested."));
        }
        catch (AggregateException e) when (e.InnerException is IOException)
        {
            // On Windows, a game that connected and exited before this started to wait is an error of the pipe ("The pipe is being closed")
            _isExiting = true;
            throw Exited("The game exited while it started");
        }

        var version = 0;
        Receive(reader => version = reader.ReadInt32(), "The game exited while it started");
        if (version != TestProtocol.Version)
        {
            _process.Kill();
            throw new InvalidOperationException(
                $"The game has another version of DNA Engine than this test: their protocols are {version} and {TestProtocol.Version}.");
        }
    }

    private void Receive(Action<BinaryReader> receive, string exitedMessage)
    {
        // Reading from a pipe has no timeout of its own, but it ends when the game does
        var isTimedOut = false;
        using var timer = new Timer(
            _ =>
            {
                Volatile.Write(ref isTimedOut, true);
                _process.Kill();
            },
            state: null,
            _timeout,
            Timeout.InfiniteTimeSpan);
        try
        {
            receive(_reader);
        }
        catch (IOException)
        {
            _isExiting = true;
            throw Volatile.Read(ref isTimedOut)
                ? new TimeoutException(WithOutput($"The game was stopped, because it didn't answer in {_timeout.TotalSeconds:0.##} s."))
                : Exited(exitedMessage);
        }
    }

    private InvalidOperationException Exited(string message)
    {
        // It can still be writing why
        var exitCode = _process.WaitForExit(TimeSpan.FromSeconds(10)) ? $", with exit code {_process.ExitCode}" : string.Empty;
        return new InvalidOperationException(WithOutput($"{message}{exitCode}."));
    }

    // The game's log usually says what's wrong
    private string WithOutput(string message)
    {
        var output = Output;
        return output.IsEmpty
            ? $"{message} It wrote nothing to the console."
            : $"{message} The last it wrote to the console:\n{string.Join('\n', output.TakeLast(OutputLinesInErrors))}";
    }

    // A frame of 1/60 s is a bit less than that in whole ticks, and 60 of them should still be a second
    private int CountFrames(TimeSpan time)
    {
        return (int)Math.Ceiling((time / FrameTime) - 0.01);
    }

    private static void Write(BinaryWriter writer, Vector2 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
    }

    private static Size ReadSize(BinaryReader reader)
    {
        return new Size { Width = reader.ReadInt32(), Height = reader.ReadInt32() };
    }
}
