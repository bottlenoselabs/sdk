// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.IO.Pipes;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The game's side of a test that runs it: does what the test says, instead of the usual loop. See <see cref="TestProtocol" />.
/// </summary>
internal sealed class TestSession : IDisposable
{
    private const int ConnectTimeoutMilliseconds = 10_000;

    private readonly Application _application;
    private readonly NamedPipeClientStream _pipe;
    private readonly BinaryReader _reader;
    private readonly BinaryWriter _writer;
    private readonly TestInput _input = new();
    private readonly List<TestCamera> _cameras = [];

    /// <summary>
    ///     Gets where the test's mouse is, as the computer's own isn't the game's.
    /// </summary>
    public Vector2 MousePosition => _input.MousePosition;

    /// <summary>
    ///     Gets or sets the text of the test's clipboard, so that the computer's own stays as it is.
    /// </summary>
    public string ClipboardText { get; set; } = string.Empty;

    /// <summary>
    ///     Gets the cameras that the test connected, so that the computer's own stay off.
    /// </summary>
    public IReadOnlyList<TestCamera> Cameras => _cameras;

    public TestSession(Application application, string pipeName)
    {
        _application = application;
        _pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
        _pipe.Connect(ConnectTimeoutMilliseconds);
        _reader = new BinaryReader(_pipe);
        // Buffered, so an answer goes in one piece
        _writer = new BinaryWriter(new BufferedStream(_pipe));
    }

    public void Dispose()
    {
        _input.Dispose();
        foreach (var camera in _cameras)
        {
            camera.Dispose();
        }

        try
        {
            // Closes the pipe too
            _writer.Dispose();
        }
        catch (IOException)
        {
            // An answer that the test didn't wait for
        }

        _reader.Dispose();
        _pipe.Dispose();
    }

    /// <summary>
    ///     Does what the test says until the game exits, or the test closes the pipe.
    /// </summary>
    public void Run()
    {
        try
        {
            _writer.Write(TestProtocol.Version);
            _writer.Flush();
            while (!_application.IsExiting)
            {
                var command = (TestCommand)_reader.ReadByte();
                // A step runs the game's own code. If that fails, the game should crash as it would without a test
                switch (command)
                {
                    case TestCommand.Step:
                        Step();
                        break;
                    case TestCommand.Replay:
                        Replay();
                        break;
                    default:
                        Answer(command);
                        break;
                }

                _writer.Flush();
            }
        }
        catch (IOException)
        {
            // The test ended, or was stopped
            _application.Exit();
        }
    }

    /// <summary>
    ///     Moves the test's mouse, for the game. The game gets the event in the next frame.
    /// </summary>
    public void MoveMouse(Window window, Vector2 position)
    {
        _input.MoveMouse(window, position);
    }

    private void Step()
    {
        var frameCount = _reader.ReadInt32();
        var deltaTime = new TimeSpan(_reader.ReadInt64());
        for (var i = 0; i < frameCount && !_application.IsExiting; i++)
        {
            if (_application.IsReplayingInput)
            {
                _application.TickReplay(deltaTime);
            }
            else
            {
                _application.Tick(deltaTime);
            }

            _input.FreeTexts();
        }

        _writer.Write(true);
        _writer.Write(_application.IsExiting);
        _writer.Write(_application.IsReplayingInput);
    }

    private void Replay()
    {
        var maximumFrameCount = _reader.ReadInt32();
        var deltaTimeAfterRecording = new TimeSpan(_reader.ReadInt64());
        var frameCount = 0;
        while (frameCount < maximumFrameCount && _application.IsReplayingInput && !_application.IsExiting)
        {
            _application.TickReplay(deltaTimeAfterRecording);
            frameCount++;
        }

        _writer.Write(true);
        _writer.Write(_application.IsExiting);
        _writer.Write(_application.IsReplayingInput);
        _writer.Write(frameCount);
    }

    // Each command reads all of its values before it does anything, so one that fails doesn't leave a part of itself for the next
    private void Answer(TestCommand command)
    {
        try
        {
            switch (command)
            {
                case TestCommand.GetWindows:
                    GetWindows();
                    break;
                case TestCommand.Screenshot:
                    TakeScreenshot();
                    break;
                case TestCommand.ConnectGamepad:
                    var gamepad = _input.ConnectGamepad();
                    _writer.Write(true);
                    _writer.Write(gamepad);
                    break;
                case TestCommand.ConnectJoystick:
                    var (axesCount, buttonsCount, hatsCount) = (_reader.ReadInt32(), _reader.ReadInt32(), _reader.ReadInt32());
                    var joystick = _input.ConnectJoystick(axesCount, buttonsCount, hatsCount);
                    _writer.Write(true);
                    _writer.Write(joystick);
                    break;
                case TestCommand.GetRumble:
                    var rumble = _input.GetRumble((uint)_reader.ReadInt32());
                    _writer.Write(true);
                    _writer.Write(rumble.LowFrequency / (float)ushort.MaxValue);
                    _writer.Write(rumble.HighFrequency / (float)ushort.MaxValue);
                    _writer.Write(rumble.LeftTrigger / (float)ushort.MaxValue);
                    _writer.Write(rumble.RightTrigger / (float)ushort.MaxValue);
                    break;
                case TestCommand.ConnectCamera:
                    var camera = new TestCamera(_cameras.Count + 1);
                    _cameras.Add(camera);
                    _writer.Write(true);
                    _writer.Write(camera.Info.Id);
                    break;
                case TestCommand.GetClipboard:
                    _writer.Write(true);
                    _writer.Write(ClipboardText);
                    break;
                case TestCommand.SetClipboard:
                    ClipboardText = _reader.ReadString();
                    _writer.Write(true);
                    break;
                case TestCommand.Command:
                    RunCommand();
                    break;
                default:
                    DoInput(command);
                    _writer.Write(true);
                    break;
            }
        }
        catch (InvalidOperationException e)
        {
            _writer.Write(false);
            _writer.Write(e.Message);
        }
    }

    private void DoInput(TestCommand command)
    {
        // A window, or a device such as a joystick or a camera
        var id = _reader.ReadInt32();
        switch (command)
        {
            case TestCommand.ResizeWindow:
                var (width, height) = (_reader.ReadInt32(), _reader.ReadInt32());
                TestInput.Resize(GetWindow(id), width, height);
                break;
            case TestCommand.CloseWindow:
                TestInput.Close(GetWindow(id));
                break;
            case TestCommand.Key:
                var (keyboard, key, isKeyDown, isRepeat) = (_reader.ReadUInt32(), _reader.ReadUInt32(), _reader.ReadBoolean(), _reader.ReadBoolean());
                TestInput.SetKey(GetWindow(id), keyboard, key, isKeyDown, isRepeat);
                break;
            case TestCommand.Text:
                var text = _reader.ReadString();
                _input.EnterText(GetWindow(id), text);
                break;
            case TestCommand.MouseMove:
                var (movedMouse, mousePosition) = (_reader.ReadUInt32(), ReadVector2());
                _input.MoveMouse(GetWindow(id), mousePosition, movedMouse);
                break;
            case TestCommand.MouseButton:
                var (clickedMouse, mouseButton) = (_reader.ReadUInt32(), (MouseButton)_reader.ReadByte());
                var (isMouseButtonDown, clicks) = (_reader.ReadBoolean(), _reader.ReadByte());
                _input.SetMouseButton(GetWindow(id), mouseButton, isMouseButtonDown, clicks, clickedMouse);
                break;
            case TestCommand.MouseWheel:
                var (turnedMouse, wheelAmount) = (_reader.ReadUInt32(), ReadVector2());
                _input.TurnMouseWheel(GetWindow(id), turnedMouse, wheelAmount);
                break;
            case TestCommand.MouseConnection:
                var isMouseConnected = _reader.ReadBoolean();
                TestInput.SetMouseConnected((uint)id, isMouseConnected);
                break;
            case TestCommand.KeyboardConnection:
                var isKeyboardConnected = _reader.ReadBoolean();
                TestInput.SetKeyboardConnected((uint)id, isKeyboardConnected);
                break;
            case TestCommand.DropFile:
                var (dropPosition, path) = (ReadVector2(), _reader.ReadString());
                _input.DropFile(GetWindow(id), dropPosition, path);
                break;
            case TestCommand.Touch:
                var (finger, phase, fingerPosition) = (_reader.ReadInt32(), (TestTouchPhase)_reader.ReadByte(), ReadVector2());
                _input.Touch(GetWindow(id), finger, phase, fingerPosition);
                break;
            case TestCommand.DisconnectJoystick:
                _input.DisconnectJoystick((uint)id);
                break;
            case TestCommand.JoystickButton:
                var (joystickButton, isJoystickButtonDown) = (_reader.ReadInt32(), _reader.ReadBoolean());
                _input.SetJoystickButton((uint)id, joystickButton, isJoystickButtonDown);
                break;
            case TestCommand.JoystickAxis:
                var (axis, value) = (_reader.ReadInt32(), _reader.ReadInt16());
                _input.SetJoystickAxis((uint)id, axis, value);
                break;
            case TestCommand.JoystickHat:
                var (hat, directions) = (_reader.ReadInt32(), (JoystickHat)_reader.ReadByte());
                _input.SetJoystickHat((uint)id, hat, directions);
                break;
            case TestCommand.PenMove:
                var penPosition = ReadVector2();
                _input.MovePen(GetWindow(id), penPosition);
                break;
            case TestCommand.PenAxis:
                var (penAxis, penValue) = ((PenAxis)_reader.ReadByte(), _reader.ReadSingle());
                _input.SetPenAxis(GetWindow(id), penAxis, penValue);
                break;
            case TestCommand.CameraPermission:
                var isApproved = _reader.ReadBoolean();
                GetCamera(id).SetPermission(isApproved);
                break;
            case TestCommand.CameraFrame:
                var (frameWidth, frameHeight) = (_reader.ReadInt32(), _reader.ReadInt32());
                var pixels = new byte[frameWidth * frameHeight * 4];
                _reader.BaseStream.ReadExactly(pixels);
                GetCamera(id).AddFrame(frameWidth, frameHeight, pixels);
                break;
            default:
                // Both have the same version, so this is a mistake in one of them
                throw new NotSupportedException($"The test sent an unknown command: {command}.");
        }
    }

    private TestCamera GetCamera(int id)
    {
        return _cameras.Single(camera => camera.Info.Id == id);
    }

    private void GetWindows()
    {
        _writer.Write(true);
        _writer.Write(Application.WindowsById.Count);
        foreach (var (id, window) in Application.WindowsById.OrderBy(pair => pair.Key))
        {
            _writer.Write(id);
            _writer.Write(window.Title);
            _writer.Write(window.Size.Width);
            _writer.Write(window.Size.Height);
            _writer.Write(window.SizeInPixels.Width);
            _writer.Write(window.SizeInPixels.Height);
        }
    }

    private void TakeScreenshot()
    {
        var windowId = _reader.ReadInt32();
        var pixels = TestScreenshot.Take(GetWindow(windowId), out var width, out var height);
        _writer.Write(true);
        _writer.Write(width);
        _writer.Write(height);
        _writer.Write(pixels);
    }

    // Not logged, as it's not typed by someone, and so that a test can measure the garbage of frames with commands: without arguments,
    // there's no array either
    private void RunCommand()
    {
        var name = _reader.ReadString();
        var count = _reader.ReadInt32();
        string[] arguments = count == 0 ? [] : new string[count];
        for (var i = 0; i < arguments.Length; i++)
        {
            arguments[i] = _reader.ReadString();
        }

        if (!_application.Commands.TryRun(name, arguments, out var output))
        {
            throw new InvalidOperationException(output);
        }

        _writer.Write(true);
        _writer.Write(output);
    }

    private Vector2 ReadVector2()
    {
        return new Vector2(_reader.ReadSingle(), _reader.ReadSingle());
    }

    private static Window GetWindow(int id)
    {
        // SDL's IDs go up, so the lowest is the first window
        if (id == 0 && Application.WindowsById.Count > 0)
        {
            id = Application.WindowsById.Keys.Min();
        }

        return Application.WindowsById.TryGetValue(id, out var window)
            ? window
            : throw new InvalidOperationException(id == 0 ? "The game has no window." : $"The game has no window with ID {id}.");
    }
}
