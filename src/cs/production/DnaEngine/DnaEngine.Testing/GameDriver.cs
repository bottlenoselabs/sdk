// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;

namespace bottlenoselabs.DnaEngine.Testing;

[PublicAPI]
public sealed class GameDriver : IDisposable
{
    private const int OutputLinesInErrors = 30;

    private const int ReplayedFramesAtOnce = 600;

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

    public TimeSpan FrameTime { get; }

    public int WindowId { get; set; }

    public int MouseId { get; set; }

    public int KeyboardId { get; set; }

    public bool IsReplayingInput { get; private set; }

    public bool HasExited => _isExiting || _isDisposed || _process.HasExited;

    public ImmutableArray<string> Output => _process.Output;

    private GameDriver(
        GameProcess process,
        NamedPipeServerStream pipe,
        GameDriverOptions options)
    {
        _process = process;
        _pipe = pipe;
        _reader = new BinaryReader(pipe);
        _writer = new BinaryWriter(new BufferedStream(pipe));
        _timeout = options.Timeout;
        FrameTime = options.FrameTime;
        IsReplayingInput = options.ReplayInputPath != null;
    }

    public static GameDriver Start(string filePath, GameDriverOptions? options = null)
    {
        options ??= new GameDriverOptions();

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
        var errors = build.StandardError.ReadToEndAsync();
        var output = build.StandardOutput.ReadToEnd().Trim();
        var errorOutput = errors.GetAwaiter().GetResult().Trim();
        build.WaitForExit();
        return build.ExitCode == 0
            ? Start(output, options)
            : throw new InvalidOperationException($"Building {projectPath} failed:\n{output}\n{errorOutput}");
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        try
        {
            _writer.Dispose();
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
        }

        _reader.Dispose();
        _pipe.Dispose();
        if (!_process.WaitForExit(TimeSpan.FromSeconds(10)))
        {
            _process.Kill();
        }

        _process.Dispose();
    }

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

    public void Step(TimeSpan time)
    {
        Step(Math.Max(CountFrames(time), 1));
    }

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

    public void KeyDown(KeyboardKey key, bool isRepeat = false)
    {
        SendKey(key, isDown: true, isRepeat);
    }

    public void KeyUp(KeyboardKey key)
    {
        SendKey(key, isDown: false, isRepeat: false);
    }

    public void TypeText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        SendInput(TestCommand.Text, WindowId, writer => writer.Write(text));
        Step();
    }

    public void Click(
        float x,
        float y,
        MouseButton button = MouseButton.Left,
        int clickCount = 1)
    {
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

    public void MoveMouseBy(float x, float y)
    {
        MoveMouse(_mousePosition.X + x, _mousePosition.Y + y);
    }

    public void MouseDown(MouseButton button = MouseButton.Left, int click = 1)
    {
        SendMouseButton(button, isDown: true, click);
    }

    public void MouseUp(MouseButton button = MouseButton.Left, int click = 1)
    {
        SendMouseButton(button, isDown: false, click);
    }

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

    public int ConnectMouse()
    {
        var id = ++_lastDeviceId;
        SendInput(TestCommand.MouseConnection, id, static writer => writer.Write(true));
        return id;
    }

    public void DisconnectMouse(int mouseId)
    {
        SendInput(TestCommand.MouseConnection, mouseId, static writer => writer.Write(false));
    }

    public int ConnectKeyboard()
    {
        var id = ++_lastDeviceId;
        SendInput(TestCommand.KeyboardConnection, id, static writer => writer.Write(true));
        return id;
    }

    public void DisconnectKeyboard(int keyboardId)
    {
        SendInput(TestCommand.KeyboardConnection, keyboardId, static writer => writer.Write(false));
    }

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

    public void Tap(float x, float y)
    {
        TouchDown(0, x, y);
        Step();
        TouchUp(0, x, y);
        Step();
    }

    public void TouchDown(
        int finger,
        float x,
        float y)
    {
        SendTouch(finger, TestTouchPhase.Down, x, y);
    }

    public void TouchMove(
        int finger,
        float x,
        float y)
    {
        SendTouch(finger, TestTouchPhase.Move, x, y);
    }

    public void TouchUp(
        int finger,
        float x,
        float y)
    {
        SendTouch(finger, TestTouchPhase.Up, x, y);
    }

    public void TouchCancel(
        int finger,
        float x,
        float y)
    {
        SendTouch(finger, TestTouchPhase.Cancel, x, y);
    }

    public GameGamepad ConnectGamepad()
    {
        var id = 0;
        Send(TestCommand.ConnectGamepad, static _ => { }, reader => id = reader.ReadInt32());
        return new GameGamepad(this, id);
    }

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

    public void MovePen(float x, float y)
    {
        SendInput(TestCommand.PenMove, WindowId, writer => Write(writer, new Vector2(x, y)));
    }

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

    public GameCamera ConnectCamera()
    {
        var id = 0;
        Send(TestCommand.ConnectCamera, static _ => { }, reader => id = reader.ReadInt32());
        return new GameCamera(this, id);
    }

    public string GetClipboardText()
    {
        var text = string.Empty;
        Send(TestCommand.GetClipboard, static _ => { }, reader => text = reader.ReadString());
        return text;
    }

    public void SetClipboardText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Send(TestCommand.SetClipboard, writer => writer.Write(text), static _ => { });
    }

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

    public void CloseWindow()
    {
        SendInput(TestCommand.CloseWindow, WindowId, static _ => { });
        Step();
    }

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
        var exitCode = _process.WaitForExit(TimeSpan.FromSeconds(10)) ? $", with exit code {_process.ExitCode}" : string.Empty;
        return new InvalidOperationException(WithOutput($"{message}{exitCode}."));
    }

    private string WithOutput(string message)
    {
        var output = Output;
        return output.IsEmpty
            ? $"{message} It wrote nothing to the console."
            : $"{message} The last it wrote to the console:\n{string.Join('\n', output.TakeLast(OutputLinesInErrors))}";
    }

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
