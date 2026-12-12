// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using bottlenoselabs.Bindings.Runtime;
using Microsoft.Extensions.Logging;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal sealed unsafe partial class TestGame(
    string drawing,
    bool isFailing,
    ApplicationOptions options) : Application(options)
{
    private const nint NativeCrashAddress = 8;

    private readonly List<string> _events = [];
    private Window _window = null!;
    private GpuDevice? _device;
    private TimeSpan _time;
    private int _updateCount;
    private bool _isDown;
    private bool _isThrowing;
    private bool _isLoggingEachFrame;
    private bool _isWritingMouseMoves = true;
    private Camera? _camera;
    private Gamepad? _gamepad;
    private TextureLoadingCheck? _textureLoading;
    private UploadJobCheck? _uploadJob;

    public int ExitCode { get; private set; }

    protected override void OnStart()
    {
        if (isFailing)
        {
            Console.Error.WriteLine("This game fails to start.");
            Environment.Exit(5);
        }

        using var options = new WindowOptions
        {
            Title = "Test game",
            Width = 320,
            Height = 200,
            IsResizable = true,
            IsEnabledCreateRenderer = drawing == "renderer",
            IsEnabledCreateSurface = drawing == "surface"
        };
        var windowResult = CreateWindow(options);
        if (!windowResult.TryGetValue(out var window))
        {
            throw new InvalidOperationException(windowResult.Error.Message);
        }

        _window = window;

        if (drawing == "gpu")
        {
            using var deviceOptions = new GpuDeviceOptions { IsDebugMode = true, UploadBytesPerFrame = TextureLoadingCheck.UploadBytesPerFrame };
            var deviceResult = CreateGpuDevice(deviceOptions);
            if (!deviceResult.TryGetValue(out _device))
            {
                throw new InvalidOperationException(deviceResult.Error.Message);
            }

            if (_device.ClaimWindow(_window).IsError)
            {
                throw new InvalidOperationException("The GPU device couldn't use the window.");
            }

            _textureLoading = new TextureLoadingCheck(_device);
            _uploadJob = new UploadJobCheck(_device);
        }
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        _isDown = true;
        Add($"key down {e.Key}{(e.IsRepeat ? " repeat" : string.Empty)}{FormatId("keyboard", e.KeyboardId)}");
        if (e.Modifiers != KeyboardModifiers.None)
        {
            Add($"{e.Button} with {e.Modifiers}");
        }

        if (e.Key == KeyboardKey.P && !e.IsRepeat)
        {
            Add($"polled {Format(_window.GetMousePosition())} {Clipboard.GetText()} {Random.Next(1000)}");
        }
        else if (e.Key == KeyboardKey.Delete)
        {
            _isThrowing = true;
        }
    }

    protected override void OnKeyUp(in KeyboardEvent e)
    {
        _isDown = false;
        Add($"key up {e.Key}{FormatId("keyboard", e.KeyboardId)}");
    }

    protected override void OnKeyboardConnected(int keyboardId)
    {
        Add($"added{FormatId("keyboard", keyboardId)}");
    }

    protected override void OnKeyboardDisconnected(int keyboardId)
    {
        Add($"removed{FormatId("keyboard", keyboardId)}");
    }

    protected override void OnMouseConnected(int mouseId)
    {
        Add($"added{FormatId("mouse", mouseId)}");
    }

    protected override void OnMouseDisconnected(int mouseId)
    {
        Add($"removed{FormatId("mouse", mouseId)}");
    }

    protected override void OnFileDropped(in FileDropEvent e)
    {
        Add($"dropped {e.Path} {Format(e.Position)} {e.Window == _window}");
    }

    protected override void OnMouseMove(in MouseMoveEvent e)
    {
        if (_isWritingMouseMoves)
        {
            Add($"mouse move {Format(e.Position)} by {Format(e.PositionDelta)}{FormatId("mouse", e.MouseId)}");
        }
    }

    protected override void OnMouseDown(in MouseButtonEvent e)
    {
        _isDown = true;
        Add($"mouse down {e.MouseButton} {Format(e.Position)}{FormatId("mouse", e.MouseId)}");
    }

    protected override void OnMouseUp(in MouseButtonEvent e)
    {
        _isDown = false;
        Add($"mouse up {e.MouseButton} {Format(e.Position)}{FormatId("mouse", e.MouseId)}");
    }

    protected override void OnMouseWheel(in MouseWheelEvent e)
    {
        Add($"wheel {Format(e.Amount)} at {Format(e.Position)}{FormatId("mouse", e.MouseId)}{(e.Window == _window ? string.Empty : " in another window")}");
    }

    protected override void OnJoystickConnected(Joystick joystick)
    {
        if (!joystick.IsGamepad)
        {
            Add($"joystick added {joystick.Name} {joystick.AxesCount} {joystick.ButtonsCount} {joystick.HatsCount}");
        }
    }

    protected override void OnJoystickDisconnected(Joystick joystick)
    {
        if (!joystick.IsGamepad)
        {
            Add($"joystick removed {joystick.Name} {joystick.GetAxis(0)} {joystick.IsButtonDown(0)} {Joysticks.Count}");
        }
    }

    protected override void OnJoystickButtonDown(in JoystickButtonEvent e)
    {
        if (!e.Joystick.IsGamepad)
        {
            Add($"joystick {e.Button} down {e.Joystick.IsButtonDown(e.Button)}");
        }
    }

    protected override void OnJoystickButtonUp(in JoystickButtonEvent e)
    {
        if (!e.Joystick.IsGamepad)
        {
            Add($"joystick {e.Button} up {e.Joystick.IsButtonDown(e.Button)}");
        }
    }

    protected override void OnJoystickAxisMove(in JoystickAxisEvent e)
    {
        if (!e.Joystick.IsGamepad)
        {
            Add(string.Create(CultureInfo.InvariantCulture, $"joystick axis {e.Axis} {e.Value:0.##} {e.RawValue} {e.Joystick.GetAxis(e.Axis):0.##}"));
        }
    }

    protected override void OnJoystickHatMove(in JoystickHatEvent e)
    {
        Add($"joystick hat {e.Hat} {e.Value} {e.Joystick.GetHat(e.Hat)}");
    }

    protected override void OnJoystickBallMove(in JoystickBallEvent e)
    {
        Add($"joystick ball {e.Ball} {Format(e.PositionDelta)}");
    }

    protected override void OnJoystickBatteryChanged(in JoystickBatteryEvent e)
    {
        Add($"joystick battery {e.State} {e.Percent?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}");
    }

    protected override void OnGamepadConnected(Gamepad gamepad)
    {
        _gamepad = gamepad;
        Add($"gamepad added {gamepad.Name} {Gamepads.Count} {Joysticks.Count}");
    }

    protected override void OnGamepadDisconnected(Gamepad gamepad)
    {
        Add($"gamepad removed {gamepad.Name} {Format(gamepad.LeftStick)} {gamepad.IsButtonDown(GamepadButton.South)} {Gamepads.Count}");
    }

    protected override void OnGamepadButtonDown(in GamepadButtonEvent e)
    {
        Add($"gamepad {Gamepad.GetMappingName(e.Button)} {e.Button} down {e.Gamepad.IsButtonDown(e.Button)}");
    }

    protected override void OnGamepadButtonUp(in GamepadButtonEvent e)
    {
        Add($"gamepad {e.Button} up {e.Gamepad.IsButtonDown(e.Button)}");
    }

    protected override void OnGamepadAxisMove(in GamepadAxisEvent e)
    {
        Add(string.Create(CultureInfo.InvariantCulture, $"gamepad {Gamepad.GetMappingName(e.Axis)} {e.Axis} {e.Value:0.##} {e.RawValue} {e.Gamepad.GetAxis(e.Axis):0.##}"));
    }

    protected override void OnCameraApproved(Camera camera)
    {
        Add($"camera approved {camera.Permission} {camera == _camera}");
    }

    protected override void OnCameraDenied(Camera camera)
    {
        Add($"camera denied {camera.Permission} {camera == _camera}");
    }

    protected override void OnPenMove(in PenMoveEvent e)
    {
        Add($"pen move {Format(e.Position)} {e.IsDown}");
    }

    protected override void OnPenAxisChanged(in PenAxisEvent e)
    {
        Add(string.Create(CultureInfo.InvariantCulture, $"pen {e.Axis} {e.Value}"));
    }

    protected override void OnTextInput(in TextInputEvent e)
    {
        Add($"text {e.Text} {e.Window == _window}");
    }

    protected override void OnTouchDown(in TouchEvent e)
    {
        Add($"finger {Format(e)} down");
    }

    protected override void OnTouchMove(in TouchEvent e)
    {
        Add($"finger {Format(e)} move by {Format(e.PositionDelta)}");
    }

    protected override void OnTouchUp(in TouchEvent e)
    {
        Add($"finger {Format(e)} up{(e.IsCanceled ? " canceled" : string.Empty)}");
    }

    protected override void OnEvent(in SDL_Event e)
    {
        switch ((SDL_EventType)e.type)
        {
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN when e.button.clicks > 1:
                Add($"click {e.button.clicks}");
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_RESIZED:
                Add($"resized {_window.Size.Width} {_window.Size.Height}");
                break;
        }
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        if (_isThrowing)
        {
            throw new NotSupportedException("This game throws.");
        }

        if (_isLoggingEachFrame && Logger.IsEnabled(LogLevel.Information))
        {
            Logger.Log(LogLevel.Information, default, "A message of a frame.", null, static (message, _) => message);
        }

        _textureLoading?.Update();
        _uploadJob?.Update();
        _time += deltaTime;
        _updateCount++;
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        var color = _isDown ? Rgba8U.Red : Rgba8U.Blue;
        if (_window.Renderer != null)
        {
            _window.Renderer.DrawColor = color;
            _window.Renderer.Clear();
            _window.Renderer.Present();
        }
        else if (_window.Surface != null)
        {
            var surface = SDL_GetWindowSurface(_window.HandleTyped);
            SDL_FillSurfaceRect(surface, null, SDL_MapSurfaceRGB(surface, color.R, color.G, color.B));
            _window.Present();
        }
        else
        {
            DrawWithGpu(_window, color);
        }
    }

    protected override void OnExit()
    {
        _camera?.Dispose();
        _device?.ReleaseWindow(_window);
        _device?.Dispose();
        _window.Dispose();
    }

    [DeveloperCommand("What happened since the last time, a line each")]
    private string Events()
    {
        var events = string.Join('\n', _events);
        _events.Clear();
        return events;
    }

    [DeveloperCommand("How many updates there were, and how long they took, in seconds")]
    private string Time()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_updateCount} {_time.TotalSeconds:0.###}");
    }

    [DeveloperCommand("Says the text back")]
    private static string Echo(string text)
    {
        return text;
    }

    [DeveloperCommand("Can't now")]
    private static void Refuse()
    {
        throw new InvalidOperationException("Not now.");
    }

    [DeveloperCommand("Starts text input, and says whether it was on, whether it started, and whether it's on")]
    private string StartText()
    {
        return $"{_window.IsTextInputActive} {!_window.StartTextInput(new Rectangle(10, 20, 1, 16)).IsError} {_window.IsTextInputActive}";
    }

    [DeveloperCommand("Stops text input, and says whether it's on")]
    private string StopText()
    {
        _window.StopTextInput();
        return $"{_window.IsTextInputActive}";
    }

    [DeveloperCommand("Rumbles the gamepad's motors or its triggers, how strong the low and the high one, for a time")]
    private string Rumble(
        RumbleMotors motors,
        float low,
        float high,
        float milliseconds)
    {
        var duration = TimeSpan.FromMilliseconds(milliseconds);
        var gamepad = _gamepad!;
        var isRumbling = motors == RumbleMotors.Triggers
            ? !gamepad.RumbleTriggers(low, high, duration).IsError
            : !gamepad.Rumble(low, high, duration).IsError;
        return $"{isRumbling} {gamepad.CanRumble} {gamepad.CanRumbleTriggers}";
    }

    [DeveloperCommand("Sends a move of a ball, and the battery, of the first joystick")]
    private void BallAndBattery()
    {
        SendBallAndBattery(Joysticks[0]);
    }

    [DeveloperCommand("Whether a key is down, by where it is on the keyboard", Name = "is-button-down")]
    private static bool IsKeyboardButtonDown(KeyboardButton button)
    {
        return Keyboard.IsButtonDown(button);
    }

    [DeveloperCommand("Turns the window's relative mouse mode on or off, and says whether it changed and whether it's on")]
    private string RelativeMouse(bool isOn)
    {
        var isChanged = !_window.SetRelativeMouseMode(isOn).IsError;
        return $"{isChanged} {_window.IsRelativeMouseMode}";
    }

    [DeveloperCommand("The size of what the window's display has for windows")]
    private string Display()
    {
        return _window.GetUsableDisplayBounds().TryGetValue(out var bounds) ? $"{bounds.Width} {bounds.Height}" : "unknown";
    }

    [DeveloperCommand("Opens the first camera, and says what it is")]
    private string OpenCamera()
    {
        _camera?.Dispose();
        _camera = null;
        if (!GetCameras().TryGetValue(out var cameras) || cameras.IsEmpty)
        {
            return "no camera";
        }

        return OpenCamera(cameras[0]).TryGetValue(out _camera) ? _camera.Info.ToString() : "no camera";
    }

    [DeveloperCommand("Opens another window, draws in it, and closes it", Name = "open-and-close-window")]
    private void OpenAndCloseAnotherWindow()
    {
        OpenAndCloseWindow();

        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    [DeveloperCommand("Asks another GPU device to capture a frame, disposes it, and says how the capture ended", Name = "capture-frame-of-disposed-device")]
    private string CaptureFrameOfDisposedDevice(string path)
    {
        if (!CreateGpuDevice().TryGetValue(out var device))
        {
            return "no device";
        }

        var requested = device.CaptureNextFrame(path);
        device.Dispose();
        if (!requested.TryGetValue(out var capture))
        {
            return requested.Error.Message;
        }

        var result = capture.Result.IsError ? capture.Result.Error.Message : "captured";
        return capture.IsDone ? $"done: {result}" : "not done";
    }

    [DeveloperCommand("Exits, with an exit code", Name = "exit")]
    private void ExitWith(int code)
    {
        ExitCode = code;
        Exit();
    }

    [DeveloperCommand("Never answers")]
    private static void Hang()
    {
        Thread.Sleep(Timeout.Infinite);
    }

    [DeveloperCommand("Ends the process, as a crash does")]
    private static void Crash()
    {
        Console.Error.WriteLine("This game crashes.");
        Environment.Exit(7);
    }

    [DeveloperCommand("Crashes in native code", Name = "crash-natively")]
    private static void CrashNatively()
    {
        Console.Error.WriteLine("This game crashes in native code.");
        ((delegate* unmanaged<void>)NativeCrashAddress)();
    }

    [DeveloperCommand("Crashes in native code, on a thread that native code made", Name = "crash-on-native-thread")]
    private static void CrashOnNativeThread()
    {
        Console.Error.WriteLine("This game crashes on a native thread.");
        if (OperatingSystem.IsWindows())
        {
            var measureString = NativeLibrary.GetExport(NativeLibrary.Load("ntdll.dll"), "strlen");
            _ = CreateThread(0, 0, measureString, NativeCrashAddress, 0, null);
        }
        else
        {
            nint thread;
            _ = PthreadCreate(&thread, 0, NativeCrashAddress, 0);
        }

        Thread.Sleep(Timeout.Infinite);
    }

    [DeveloperCommand("Ends the process with Environment.FailFast", Name = "fail-fast")]
    private static void FailFast()
    {
        Environment.FailFast("This game fails fast.");
    }

    [DeveloperCommand("Throws on another thread", Name = "throw-on-other-thread")]
    private static void ThrowOnOtherThread()
    {
        new Thread(static () => throw new NotSupportedException("This game throws on another thread.")).Start();
        Thread.Sleep(Timeout.Infinite);
    }

    [DeveloperCommand("The path of the log file, or none", Name = "log-file")]
    private string LogFileOrNone()
    {
        return LogFilePath ?? "none";
    }

    [DeveloperCommand("Logs a message", Name = "log")]
    private void LogMessage(LogLevel level)
    {
        if (Logger.IsEnabled(level))
        {
            Logger.Log(level, default, $"A message that's {level}.", null, static (message, _) => message);
        }
    }

    [DeveloperCommand("Throws in the next frame")]
    private void Throw()
    {
        _isThrowing = true;
    }

    [DeveloperCommand("Logs a message in each frame")]
    private void LogEachFrame()
    {
        _isLoggingEachFrame = true;
    }

    [DeveloperCommand("Stops writing down the moves of the mouse")]
    private void WithoutMouseMoves()
    {
        _isWritingMouseMoves = false;
    }

    [DeveloperCommand("The path of the recording of input, or none", Name = "input-recording")]
    private string InputRecordingOrNone()
    {
        return InputRecordingPath ?? "none";
    }

    [DeveloperCommand("The seed of the random numbers, and the next number", Name = "random")]
    private string RandomNumber()
    {
        return $"{Random.Seed} {Random.Next()}";
    }

    [DeveloperCommand("How much memory the process has allocated, in bytes")]
    private static long Allocated()
    {
        return GC.GetTotalAllocatedBytes(true);
    }

    [DeveloperCommand("Loads the cooked textures, and says what they are")]
    private string CookedTextures()
    {
        return CookedTextureCheck.Run(_device!);
    }

    [DeveloperCommand("Writes a cooked texture, a damaged one or none in a folder, and loads it, which waits for it")]
    private string LoadTexture(string folder, TextureLoadingFile file)
    {
        return _textureLoading!.Load(folder, file);
    }

    [DeveloperCommand("Writes a cooked texture, a damaged one or none in a folder, and loads it as a job")]
    private void LoadTextureAsJob(string folder, TextureLoadingFile file)
    {
        _textureLoading!.LoadAsJob(folder, file);
    }

    [DeveloperCommand("How loading the texture went: loading, failed and why, or loaded in how many frames and what's wrong on the GPU")]
    private string LoadedTexture()
    {
        return _textureLoading?.Result ?? "not started";
    }

    [DeveloperCommand("Uploads a buffer bigger than a frame's upload budget, as a job")]
    private void UploadBufferAsJob()
    {
        _uploadJob!.UploadAsJob();
    }

    [DeveloperCommand("How uploading the buffer went: uploading, failed and why, or uploaded in how many frames")]
    private string UploadedBuffer()
    {
        return _uploadJob?.Result ?? "not started";
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SendBallAndBattery(Joystick joystick)
    {
        var e = default(SDL_Event);
        e.jball.type = SDL_EventType.SDL_EVENT_JOYSTICK_BALL_MOTION;
        e.jball.which.Data = (uint)joystick.Id;
        e.jball.ball = 1;
        e.jball.xrel = 5;
        e.jball.yrel = -7;
        SDL_PushEvent(&e);

        e = default;
        e.jbattery.type = SDL_EventType.SDL_EVENT_JOYSTICK_BATTERY_UPDATED;
        e.jbattery.which.Data = (uint)joystick.Id;
        e.jbattery.state = SDL_PowerState.SDL_POWERSTATE_CHARGING;
        e.jbattery.percent = 80;
        SDL_PushEvent(&e);

        e.jbattery.state = SDL_PowerState.SDL_POWERSTATE_ERROR;
        e.jbattery.percent = -1;
        SDL_PushEvent(&e);
    }

    [DeveloperCommand("What the keyboard's layout has where", Name = "keyboard")]
    private static string TestKeyboard()
    {
        var isFound = Keyboard.TryGetButton(KeyboardKey.Return, out var button, out var modifiers);
        var lines = new List<string> { $"{isFound} {button} {modifiers} {Keyboard.GetKey(button)}" };
        isFound = Keyboard.TryGetButton((KeyboardKey)0x1F600, out button, out modifiers);
        lines.Add($"{isFound} {button} {modifiers}");
        lines.Add($"{Keyboard.TryGetButton(KeyboardKey.A, out button, out _)} {(char)Keyboard.GetKey(button, KeyboardModifiers.Shift)}");
        Keyboard.IsToldApartOnWindows = true;
        lines.Add($"{Keyboard.IsToldApartOnWindows}");
        Keyboard.IsToldApartOnWindows = false;
        lines.Add($"{Keyboard.IsToldApartOnWindows}");
        return string.Join('\n', lines);
    }

    [DeveloperCommand("Draws a texture with a palette, and says what it drew", Name = "palette")]
    private string TestPalette()
    {
        var renderer = _window.Renderer!;
        if (!Palette.Create([Rgba8U.Red, Rgba8U.Blue]).TryGetValue(out var palette) ||
            !renderer.CreateTexture(2, 1, TextureAccess.Static, PixelFormat.Index8).TryGetValue(out var texture))
        {
            return "not created";
        }

        using (palette)
        using (texture)
        {
            var lines = new List<string> { $"{palette.Count} {texture.Palette == null} {texture.ScaleMode}" };
            texture.Palette = palette;
            texture.ScaleMode = ScaleMode.Nearest;
            texture.Update([0, 1], 2);
            lines.Add($"{texture.Palette == palette} {texture.ScaleMode} {ReadPixels(renderer, texture)}");
            palette.SetColors([Rgba8U.White], 1);
            lines.Add(ReadPixels(renderer, texture));
            lines.Add(GetError(() => palette.SetColors([Rgba8U.White], 2)));
            lines.Add(GetError(() => palette.SetColors([Rgba8U.White], -1)));
            lines.Add(GetError(() => _ = Palette.Create([])));

            palette.Dispose();
            lines.Add(ReadPixels(renderer, texture));
            return string.Join('\n', lines);
        }
    }

    private static string ReadPixels(Renderer2D renderer, Texture texture)
    {
        renderer.RenderTexture(texture);
        if (!renderer.ReadPixels(new Rectangle(159, 100, 2, 1)).TryGetValue(out var drawn))
        {
            return "not read";
        }

        var surfaceResult = drawn.ConvertTo(PixelFormat.Abgr8888);
        drawn.Dispose();
        if (!surfaceResult.TryGetValue(out var surface))
        {
            return "not converted";
        }

        using (surface)
        {
            return Convert.ToHexString(surface.Pixels[..8]);
        }
    }

    [DeveloperCommand("Puts sound in a stream that's paused, and says what it has", Name = "sound")]
    private string TestSound()
    {
        var spec = new AudioSpec(AudioFormat.Signed16, 2, 48000);
        if (!OpenAudioStream(spec).TryGetValue(out var stream))
        {
            return "no sound";
        }

        using (stream)
        {
            var lines = new List<string> { CString.ToString(SDL_GetCurrentAudioDriver()), $"frame {spec.FrameSize}" };
            stream.Put<short>([1, 2, 3, 4]);
            lines.Add($"put {stream.QueuedSize}");
            stream.PutChannels(new byte[6], default);
            lines.Add($"put channels {stream.QueuedSize}");
            stream.Clear();
            lines.Add($"clear {stream.QueuedSize}");
            stream.Gain = 0.5f;
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"gain {stream.Gain}"));
            lines.Add(GetError(() => stream.PutChannels(new byte[6])));
            lines.Add(GetError(() => stream.PutChannels(new byte[6], new byte[4])));
            lines.Add(GetError(() => stream.PutChannels(new byte[5], default)));
            lines.Add(GetError(() => stream.PutChannels(default, default)));
            lines.Add(GetError(() => stream.Put<short>([1, 2, 3])));
            return string.Join('\n', lines);
        }
    }

    [DeveloperCommand("Makes a cursor of what the window shows, and sets it", Name = "cursor")]
    private string TestCursor()
    {
        var renderer = _window.Renderer!;
        if (!renderer.ReadPixels(new Rectangle(0, 0, 16, 16)).TryGetValue(out var image) ||
            !renderer.ReadPixels(new Rectangle(0, 0, 32, 32)).TryGetValue(out var largerImage))
        {
            return "not read";
        }

        using (image)
        using (largerImage)
        {
            var lines = new List<string> { $"hot spot outside {Cursor.Create(image, 16, 0).TryGetValue(out _)}" };
            if (!Cursor.Create(image, 15, 15, largerImage).TryGetValue(out var cursor))
            {
                return "not created";
            }

            using (cursor)
            {
                Cursor = cursor;
                lines.Add($"set {Cursor == cursor}");
            }

            lines.Add($"disposed {Cursor == null}");
            Cursor = null;
            lines.Add($"usual {Cursor == null}");
            return string.Join('\n', lines);
        }
    }

    [DeveloperCommand("Loads files, and says what it loaded", Name = "files")]
    private string TestFiles()
    {
        if (!FileSystem.CreateQueue().TryGetValue(out var queue))
        {
            return "no queue";
        }

        using (queue)
        {
            var lines = new List<string> { $"missing {!queue.Load("Missing.txt").IsError} {queue.Count}" };
            const string name = "DnaEngine.Testing.Tests.Game.dll";
            lines.Add($"loading {!queue.Load(name).IsError} {!queue.Load(name).IsError} {queue.Count}");
            for (var i = 0; i < 2; i++)
            {
                var path = string.Empty;
                var fileResult = default(Result<NativeFile>);
                SpinWait.SpinUntil(() => queue.TryTake(out path, out fileResult), TimeSpan.FromSeconds(20));
                if (!fileResult.TryGetValue(out var file))
                {
                    return "not loaded";
                }

                using (file)
                {
                    var isSame = file.Bytes.SequenceEqual(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, name)));
                    lines.Add($"loaded {path == name} {isSame} {queue.Count} {FileSystem.LoadImage(file).TryGetValue(out _)}");
                }
            }

            _ = queue.Load(name);
            return string.Join('\n', lines);
        }
    }

    private static string GetError(Action action)
    {
        var logger = Checks.Logger;
        var checks = new CheckLog();
        Checks.Logger = checks;
        try
        {
            action();
            return checks.FailedCount > 0 ? "check failed" : "no error";
        }
        finally
        {
            Checks.Logger = logger;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OpenAndCloseWindow()
    {
        using var options = new WindowOptions { Title = "Other window", Width = 160, Height = 100, IsStartingHidden = true };
        if (!CreateWindow(options).TryGetValue(out var window))
        {
            throw new InvalidOperationException("Creating the other window failed.");
        }

        using (window)
        {
            if (_device!.ClaimWindow(window).IsError)
            {
                throw new InvalidOperationException("The GPU device couldn't use the other window.");
            }

            DrawWithGpu(window, Rgba8U.Blue);
            _device.ReleaseWindow(window);
        }
    }

    private void DrawWithGpu(Window window, Rgba8U color)
    {
        if (!_device!.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (commandBuffer.TryGetSwapchainTexture(window, out var texture))
        {
            commandBuffer.BeginRenderPass(
                null,
                new GpuRenderTargetInfoColor
                {
                    Texture = texture,
                    ClearColor = new Rgba32F(color.R / 255f, color.G / 255f, color.B / 255f, 1),
                    LoadOperation = GpuRenderTargetLoadOperation.Clear,
                    StoreOp = GpuRenderTargetStoreOp.Store
                }).End();
        }

        commandBuffer.Submit();
    }

    private void Add(string text)
    {
        _events.Add(text);
    }

    private static string FormatId(string device, int id)
    {
        return id == 0 ? string.Empty : $" {device} {id}";
    }

    private string Format(in TouchEvent e)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{e.FingerId} {Format(e.Position)} {e.Pressure}{(e.Window == _window ? string.Empty : " in another window")}");
    }

    private static string Format(Vector2 value)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{value.X:0.##},{value.Y:0.##}");
    }

    private enum RumbleMotors
    {
        Both,
        Triggers
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateThread")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial nint CreateThread(
        nint attributes,
        nuint stackSize,
        nint start,
        nint parameter,
        uint flags,
        uint* threadId);

    [LibraryImport("libc", EntryPoint = "pthread_create")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static partial int PthreadCreate(
        nint* thread,
        nint attributes,
        nint start,
        nint argument);
}
