// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Represents an application using SDL.
/// </summary>
[PublicAPI]
public abstract unsafe partial class Application : Disposable
{
    private bool _isExiting;
    private bool _hasSignal;
    private volatile bool _isInBackground;
    private ulong _previousTime;
    private int _renderedFramesCount;
    private TimeSpan _frameCounterAccumulatedTime;

    private readonly ILoggerFactory _loggerFactory;

    // When the application has no logger factory of its own
    private readonly EngineLoggerFactory? _engineLoggerFactory;
    private readonly LogHistoryProvider _logHistoryProvider;
    private readonly List<GpuDevice> _gpuDevices = [];
    private readonly LogLevel _sdlLogLevel;
    private readonly bool _isEnabledPoolLeakTracking;

    private readonly string? _testPipeName;

    private static readonly TimeSpan FramesCounterElapsedTime = TimeSpan.FromSeconds(1);

    // About 60 updates a second
    private const int NotDrawnWaitMilliseconds = 16;

    /// <summary>
    ///     Gets the logger of the application.
    /// </summary>
    public ILogger<Application> Logger { get; }

    /// <summary>
    ///     Gets the <see cref="bottlenoselabs.DnaEngine.Platform" /> of the application.
    /// </summary>
    public Platform Platform { get; internal set; }

    /// <summary>
    ///     Gets the <see cref="NativeFileSystem" /> of the application.
    /// </summary>
    public NativeFileSystem FileSystem { get; }

    /// <summary>
    ///     Gets the application's cooked assets: where they are, and whether they're reloaded when they change.
    /// </summary>
    public Assets Assets { get; }

    /// <summary>
    ///     Gets a value indicating whether the application runs without showing any window. See <see cref="ApplicationOptions.IsHidden" />.
    ///     Don't show or raise windows with SDL's own functions when it does.
    /// </summary>
    public bool IsHidden { get; }

    /// <summary>
    ///     Gets a value indicating whether a test runs the application, with <c>bottlenoselabs.DnaEngine.Testing</c>. It's hidden then, and only
    ///     updates and draws when the test says so. Games can use it to leave a player's saved games and settings alone.
    /// </summary>
    public bool IsTesting => _testPipeName != null;

    internal bool IsExiting => _isExiting;

    // While a test runs the application
    internal TestSession? TestSession { get; private set; }

    /// <summary>
    ///     Gets the current rendered frames per second (FPS).
    /// </summary>
    public int FramesPerSecond { get; private set; }

    /// <summary>
    ///     Initializes a new instance of the <see cref="Application" /> class.
    /// </summary>
    /// <param name="options">The application options.</param>
    protected Application(ApplicationOptions? options = null)
    {
        // Default options are only read here, so dispose them (and their native allocator) when done
        using var defaultOptions = options == null ? new ApplicationOptions() : null;
        options ??= defaultOptions!;
        _sdlLogLevel = options.SdlLogLevel;
        _isEnabledPoolLeakTracking = options.IsEnabledPoolLeakTracking;
        _startCommands = [.. options.StartCommands];
        _testPipeName = Environment.GetEnvironmentVariable(TestProtocol.PipeNameVariable) is { Length: > 0 } pipeName ? pipeName : null;
        IsHidden = options.IsHidden || IsTesting;

        // First, so that the application has the recorded run's random numbers from the start. One that can't be replayed stops Run
        if (options.ReplayInputPath != null)
        {
            _inputReplay = TryOpenInputReplay(options.ReplayInputPath, out _inputReplayError);
        }

        var randomSeed = _inputReplay?.Recording.RandomSeed ?? options.RandomSeed;
        Random = randomSeed == null ? new RandomNumbers() : new RandomNumbers(randomSeed.Value);

        // A test leaves the files of whoever runs it alone
        string? logFileError = null;
        var loggerFactory = options.LoggerFactory ?? NullLoggerFactory.Instance;
        (_product, var company, _version) = GetIdentity();
        if (options.IsEnabledLogFile ?? !IsTesting)
        {
            _logFile = TryCreateLogFile(options, _product, company, _version, out logFileError);
        }

        // Not a replay, which would push a play test's recording out of the folder
        string? inputRecordingError = null;
        if (options.IsRecordingInput && options.ReplayInputPath == null)
        {
            _inputRecorder = TryCreateInputRecorder(options, company, _version, Random.Seed, out inputRecordingError);
        }

        // The application's own loggers write to the file and the history too, with the levels that its factory has for them
        _logHistoryProvider = new LogHistoryProvider(LogHistory);
        if (loggerFactory is NullLoggerFactory)
        {
            _engineLoggerFactory = new EngineLoggerFactory(_logFile == null ? [_logHistoryProvider] : [_logFile, _logHistoryProvider]);
            loggerFactory = _engineLoggerFactory;
        }
        else
        {
            if (_logFile != null)
            {
                loggerFactory.AddProvider(_logFile);
            }

            loggerFactory.AddProvider(_logHistoryProvider);
        }

        // A hidden application shows no windows, also no dialog
        _isEnabledCrashDialog = options.IsEnabledCrashDialog && !IsHidden;
        _mainThreadId = Environment.CurrentManagedThreadId;
        if (_logFile != null || _isEnabledCrashDialog || _inputRecorder != null)
        {
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            _isHandlingUnhandledExceptions = true;
        }

        _loggerFactory = loggerFactory;
        Logger = _loggerFactory.CreateLogger<Application>();
        Error.LoggerNativeFunction = _loggerFactory.CreateLogger("Interop");
        Checks.Logger = _loggerFactory.CreateLogger(nameof(Checks));
        Jobs = CreateJobs(options);
        FileSystem = new NativeFileSystem(_loggerFactory.CreateLogger<NativeFileSystem>(), options.IsEnabledPoolLeakTracking);
        Assets = new Assets(_loggerFactory.CreateLogger<Assets>(), options);
        if (logFileError != null)
        {
            LogLogFileFailed(Logger, logFileError);
        }

        if (inputRecordingError != null)
        {
            LogInputRecordingFailed(Logger, inputRecordingError);
        }

        WriteInputRecordingToLogFile();
    }

    /// <summary>
    ///     Call this method to begin running the application loop and start processing events for the application.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     Failed to initialize SDL, or <see cref="ApplicationOptions.ReplayInputPath" /> isn't a recording that can be replayed.
    /// </exception>
    public void Run()
    {
        // Not with the input of whoever runs it instead
        if (_inputReplayError != null)
        {
            throw new InvalidOperationException(_inputReplayError);
        }

        Initialize(this);
        _mainThreadId = Environment.CurrentManagedThreadId;
        Jobs.MainThreadId = _mainThreadId;

        // On macOS 14 and later, SDL doesn't bring the app to the front when it starts. macOS does that itself for an .app bundle
        // opened from Finder or the Dock, but not for a plain executable run from a terminal, as `dotnet run` runs a Debug game: its
        // window opens without keyboard focus, and key presses go to the terminal. Outside a bundle, ask SDL to bring it to the
        // front. Set with normal priority, so the SDL_MAC_BACKGROUND_APP environment variable still wins
        if (IsHidden)
        {
            // No icon in the Dock either
            _ = SDL_SetHint(SDL_HINT_MAC_BACKGROUND_APP, (CString)"1"u8);
        }
        else if (OperatingSystem.IsMacOS() && !AppContext.BaseDirectory.Contains(".app/Contents/", StringComparison.Ordinal))
        {
            _ = SDL_SetHint(SDL_HINT_MAC_BACKGROUND_APP, (CString)"0"u8);
        }

        if (IsTesting || _inputReplay != null)
        {
            // SDL only listens to gamepads while one of the application's windows has the focus, which a hidden one never has. A replay's
            // gamepads are the application's whatever has the focus
            _ = SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, (CString)"1"u8);
        }

        // A cursor's larger images are for displays at a larger scale. macOS and Wayland use them anyway
        _ = SDL_SetHint(SDL_HINT_MOUSE_DPI_SCALE_CURSORS, (CString)"1"u8);

        if (!SDL_Init(SDL_INIT_VIDEO | SDL_INIT_GAMEPAD))
        {
            Error.NativeFunctionFailed(nameof(SDL_Init), isExceptionThrown: true);
            return;
        }

        if (!SDL_AddEventWatch(new SDL_EventFilter(&OnEventWatch), null))
        {
            Error.NativeFunctionFailed(nameof(SDL_AddEventWatch), isExceptionThrown: true);
            return;
        }

        WriteDisplaysToLogFile();
        if (_testPipeName != null)
        {
            RunTest(_testPipeName);
            return;
        }

        // Ctrl+C, the end of the process, and closing its terminal. SDL would do this, but not when there are handlers already, as .NET has
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, OnSignal);
        using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnSignal);
        using var hangUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, OnSignal);
        AddOwnCommands();
        OnStart();
        RunStartCommands();
        Loop();
        OnExit();
        Jobs.Dispose();
        DisconnectAll();
    }

    /// <summary>
    ///     Call this method to exit the application at the beginning of the next frame.
    /// </summary>
    public void Exit()
    {
        _isExiting = true;
    }

    /// <summary>
    ///     Creates a new <see cref="Window" /> class instance.
    /// </summary>
    /// <param name="options">
    ///     The parameters used to create the window.
    /// </param>
    /// <returns>A new <see cref="Window" /> instance.</returns>
    /// <exception cref="InvalidOperationException">
    ///     <see cref="WindowOptions.IsEnabledCreateSurface" /> and
    ///     <see cref="WindowOptions.IsEnabledCreateRenderer" /> can not both be enabled at the same time.
    /// </exception>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public Window CreateWindow(WindowOptions options)
    {
        var window = new Window(options);
        if (window.Renderer != null)
        {
            WriteToLogFile($"2D renderer: \"{window.Renderer.Name}\"");
        }

        return window;
    }

    /// <summary>
    ///     Creates a new <see cref="GpuDevice" /> class instance.
    /// </summary>
    /// <param name="options">
    ///     The parameters to used to create the <see cref="GpuDevice" />. If <c>null</c>, sensible defaults are used.
    /// </param>
    /// <returns>A new <see cref="GpuDevice" /> instance.</returns>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public GpuDevice CreateGpuDevice(GpuDeviceOptions? options = null)
    {
        var logger = _loggerFactory.CreateLogger<GpuDevice>();
        var device = new GpuDevice(logger, options, _isEnabledPoolLeakTracking);
        // Tracked for hot reload: shaders loaded from assets are reloaded on each device
        _gpuDevices.Add(device);
        WriteGpuDeviceToLogFile(device);
        return device;
    }

    /// <summary>
    ///     Gets the power of the computer or phone that the application runs on. It changes rarely, so there's no need to get it in each frame.
    /// </summary>
    /// <returns>The power.</returns>
    public static PowerInfo GetPowerInfo()
    {
        int seconds;
        int percent;
        var state = SDL_GetPowerInfo(&seconds, &percent);
        if (state == SDL_PowerState.SDL_POWERSTATE_ERROR)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetPowerInfo));
        }

        return new PowerInfo(ToPowerState(state), ToPercent(percent), seconds < 0 ? null : TimeSpan.FromSeconds(seconds));
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        Exit();
        Jobs.Dispose();
        Assets.Dispose();
        if (_isHandlingUnhandledExceptions)
        {
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        }

        _inputReplay?.Dispose();
        _inputRecorder?.Dispose();
        _engineLoggerFactory?.Dispose();
        _logHistoryProvider.Dispose();
        _logFile?.Dispose();
    }

    /// <summary>
    ///     Called when the application is starting.
    /// </summary>
    protected virtual void OnStart()
    {
    }

    /// <summary>
    ///     Called when the application is exiting.
    /// </summary>
    protected virtual void OnExit()
    {
    }

    /// <summary>
    ///     Called when the mouse moves.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnMouseMove(in MouseMoveEvent e)
    {
    }

    /// <summary>
    ///     Called when a mouse button is pressed down.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnMouseDown(in MouseButtonEvent e)
    {
    }

    /// <summary>
    ///     Called when a mouse button is released.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnMouseUp(in MouseButtonEvent e)
    {
    }

    /// <summary>
    ///     Called when the wheel of a mouse is turned, or something else that scrolls, such as two fingers on a touchpad.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnMouseWheel(in MouseWheelEvent e)
    {
    }

    /// <summary>
    ///     Called when a keyboard key is pressed down.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnKeyDown(in KeyboardEvent e)
    {
    }

    /// <summary>
    ///     Called when a keyboard key is released.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnKeyUp(in KeyboardEvent e)
    {
    }

    /// <summary>
    ///     Called when an event is received from SDL.
    /// </summary>
    /// <param name="e">The event.</param>
    protected virtual void OnEvent(in SDL_Event e)
    {
    }

    /// <summary>
    ///     Called when the application determines it is time to update a frame. This is where your application would
    ///     update its state.
    /// </summary>
    /// <param name="deltaTime">The time passed since the last call to <see cref="OnUpdate" />.</param>
    protected virtual void OnUpdate(TimeSpan deltaTime)
    {
    }

    /// <summary>
    ///     Called at the start of a frame for each cooked asset file that changed, when <see cref="DnaEngine.Assets.IsHotReloadEnabled" />
    ///     is on, after shaders loaded from assets were reloaded. Override it to reload other assets.
    /// </summary>
    /// <param name="path">
    ///     The file's path relative to <see cref="DnaEngine.Assets.Directory" />, with forward slashes, such as
    ///     <c>Textures/Player.png</c>.
    /// </param>
    protected virtual void OnAssetChanged(string path)
    {
    }

    /// <summary>
    ///     Called when the application determines it is time to draw a frame. This is where your application would
    ///     perform rendering. It isn't called while all windows are minimized or completely covered by others;
    ///     <see cref="OnUpdate" /> still is, about 60 times a second.
    /// </summary>
    /// <param name="deltaTime">The time passed since the last call to <see cref="OnDraw" />.</param>
    protected virtual void OnDraw(TimeSpan deltaTime)
    {
    }

    // Hot reload, at the start of a frame, on the main thread: shaders loaded from assets on each GPU device, then the game's own
    private void ReloadChangedAssets()
    {
        if (!Assets.IsHotReloadEnabled)
        {
            return;
        }

        var changes = Assets.TakeChanges();
        if (changes.Count == 0)
        {
            return;
        }

        _gpuDevices.RemoveAll(device => device.IsDisposed);
        foreach (var device in _gpuDevices)
        {
            device.ReloadAssets(changes);
        }

        foreach (var path in changes)
        {
            Assets.RaiseChanged(path);
            OnAssetChanged(path);
        }
    }

    private void RunTest(string pipeName)
    {
        using var session = new TestSession(this, pipeName);
        TestSession = session;
        AddOwnCommands();
        OnStart();
        RunStartCommands();
        session.Run();
        OnExit();
        Jobs.Dispose();
        DisconnectAll();
        TestSession = null;
    }

    // On another thread. Quits as when the window is closed, so that OnExit is called. The second time, the process ends at once, in case the
    // application hangs
    private void OnSignal(PosixSignalContext context)
    {
        if (Interlocked.Exchange(ref _hasSignal, true))
        {
            return;
        }

        var e = default(SDL_Event);
        e.type = (uint)SDL_EventType.SDL_EVENT_QUIT;
        context.Cancel = SDL_PushEvent(&e);
    }

    private void Loop()
    {
        _previousTime = SDL_GetPerformanceCounter();

        while (!_isExiting)
        {
            // A replay keeps its own pace
            var isDrawn = _inputReplay != null ? TickReplay(AdvanceTime(), isAtRecordedPace: true) : Tick(AdvanceTime());
            if (!isDrawn && !_isExiting && _inputReplay == null)
            {
                // Drawing waits for the screen. Without it, this would go around as fast as it can, and use all of a CPU core. An event ends
                // the wait early, and stays in the queue
                _ = SDL_WaitEventTimeout(null, NotDrawnWaitMilliseconds);
            }
        }
    }

    // Returns whether the application could draw
    internal bool Tick(TimeSpan deltaTime)
    {
        PollEvents();
        return Update(deltaTime, isDrawing: true);
    }

    // After the frame's events. Returns whether the application drew
    private bool Update(TimeSpan deltaTime, bool isDrawing)
    {
        // Before the application's own code, so that the recording has the frame of an exception that ends it
        _inputRecorder?.RecordFrame(deltaTime);
        BeginJobsFrame();
        ReloadChangedAssets();
        OnUpdate(deltaTime);

        var isDrawn = isDrawing && !_isInBackground && IsAnyWindowVisible();
        if (isDrawn)
        {
            Jobs.IsDrawing = true;
            OnDraw(deltaTime);
            Jobs.IsDrawing = false;
            _renderedFramesCount++;
        }

        CalculateFramesPerSecond(deltaTime);
        return isDrawn;
    }

    // With no windows at all, the application draws something else, such as into textures
    private static bool IsAnyWindowVisible()
    {
        foreach (var window in WindowsById.Values)
        {
            if (!window.IsOccluded)
            {
                return true;
            }
        }

        return WindowsById.Count == 0;
    }

    private void PollEvents()
    {
        SDL_Event e;
        while (SDL_PollEvent(&e))
        {
            var joystick = _inputRecorder is { IsRecording: true } ? RecordEvent(e) : null;
            HandleEvent(e);
            if (joystick != null)
            {
                SDL_CloseJoystick(joystick);
            }
        }
    }

    private TimeSpan AdvanceTime()
    {
        var currentTime = SDL_GetPerformanceCounter();
        var deltaTime = currentTime - _previousTime;
        _previousTime = currentTime;
        var deltaSeconds = (double)deltaTime / SDL_GetPerformanceFrequency();
        var deltaTicks = (long)(deltaSeconds * TimeSpan.TicksPerSecond);
        var timeAdvanced = new TimeSpan(deltaTicks);
        return timeAdvanced;
    }

    private void CalculateFramesPerSecond(TimeSpan deltaTime)
    {
        _frameCounterAccumulatedTime += deltaTime;
        if (_frameCounterAccumulatedTime < FramesCounterElapsedTime)
        {
            return;
        }

        _frameCounterAccumulatedTime -= FramesCounterElapsedTime;
        FramesPerSecond = _renderedFramesCount;
        _renderedFramesCount = 0;
    }

    // A replay has the device of touch events, which SDL doesn't know
    private void HandleEvent(in SDL_Event e, SDL_TouchDeviceType? touchDeviceType = null)
    {
        if (OnPreviewEvent(e))
        {
            return;
        }

        var eventType = (SDL_EventType)e.type;
        switch (eventType)
        {
            case SDL_EventType.SDL_EVENT_QUIT:
                {
                    _isExiting = true;
                    break;
                }

            case SDL_EventType.SDL_EVENT_WINDOW_RESIZED:
                {
                    var windowId = (int)e.window.windowID.Data;
                    // NOTE: The window can be gone by now, or was created outside of managed C# code.
                    if (WindowsById.TryGetValue(windowId, out var window))
                    {
                        window.OnResize();
                    }

                    break;
                }

            case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
                {
                    HandleMouseMotionEvent(e.motion);
                    break;
                }

            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP:
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN:
                {
                    HandleMouseButtonEvent(e.button);
                    break;
                }

            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                {
                    HandleMouseWheelEvent(e.wheel);
                    break;
                }

            case SDL_EventType.SDL_EVENT_KEY_DOWN:
            case SDL_EventType.SDL_EVENT_KEY_UP:
                {
                    HandleKeyboardEvent(e.key);
                    break;
                }

            case SDL_EventType.SDL_EVENT_TEXT_INPUT:
                {
                    HandleTextInputEvent(e.text);
                    break;
                }

            case SDL_EventType.SDL_EVENT_FINGER_DOWN:
            case SDL_EventType.SDL_EVENT_FINGER_MOTION:
            case SDL_EventType.SDL_EVENT_FINGER_UP:
            case SDL_EventType.SDL_EVENT_FINGER_CANCELED:
                {
                    HandleTouchEvent(e.tfinger, touchDeviceType ?? SDL_GetTouchDeviceType(e.tfinger.touchID));
                    break;
                }

            case SDL_EventType.SDL_EVENT_MOUSE_ADDED:
                {
                    OnMouseConnected((int)e.mdevice.which.Data);
                    break;
                }

            case SDL_EventType.SDL_EVENT_MOUSE_REMOVED:
                {
                    OnMouseDisconnected((int)e.mdevice.which.Data);
                    break;
                }

            case SDL_EventType.SDL_EVENT_KEYBOARD_ADDED:
                {
                    OnKeyboardConnected((int)e.kdevice.which.Data);
                    break;
                }

            case SDL_EventType.SDL_EVENT_KEYBOARD_REMOVED:
                {
                    OnKeyboardDisconnected((int)e.kdevice.which.Data);
                    break;
                }

            case SDL_EventType.SDL_EVENT_DROP_FILE:
                {
                    HandleFileDropEvent(e.drop);
                    break;
                }

            case SDL_EventType.SDL_EVENT_JOYSTICK_ADDED:
            case SDL_EventType.SDL_EVENT_JOYSTICK_REMOVED:
            case SDL_EventType.SDL_EVENT_JOYSTICK_BUTTON_DOWN:
            case SDL_EventType.SDL_EVENT_JOYSTICK_BUTTON_UP:
            case SDL_EventType.SDL_EVENT_JOYSTICK_AXIS_MOTION:
            case SDL_EventType.SDL_EVENT_JOYSTICK_HAT_MOTION:
            case SDL_EventType.SDL_EVENT_JOYSTICK_BALL_MOTION:
            case SDL_EventType.SDL_EVENT_JOYSTICK_BATTERY_UPDATED:
                {
                    HandleJoystickEvent(e);
                    break;
                }

            case SDL_EventType.SDL_EVENT_GAMEPAD_ADDED:
            case SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED:
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN:
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP:
            case SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION:
                {
                    HandleGamepadEvent(e);
                    break;
                }

            case SDL_EventType.SDL_EVENT_CAMERA_DEVICE_APPROVED:
            case SDL_EventType.SDL_EVENT_CAMERA_DEVICE_DENIED:
                {
                    HandleCameraEvent(e.cdevice);
                    break;
                }

            case SDL_EventType.SDL_EVENT_PEN_MOTION:
                {
                    HandlePenMotionEvent(e.pmotion);
                    break;
                }

            case SDL_EventType.SDL_EVENT_PEN_AXIS:
                {
                    HandlePenAxisEvent(e.paxis);
                    break;
                }
        }

        OnEvent(e);
    }

    private void HandleMouseMotionEvent(in SDL_MouseMotionEvent mouseMotionEvent)
    {
        var windowId = (int)mouseMotionEvent.windowID.Data;
        if (!WindowsById.TryGetValue(windowId, out var window))
        {
            // NOTE: Window must be created outside of managed C# code.
            window = null!;
        }

        var position = new Vector2(mouseMotionEvent.x, mouseMotionEvent.y);
        var positionDelta = new Vector2(mouseMotionEvent.xrel, mouseMotionEvent.yrel);
        var mouseButtonState = (MouseButtonState)mouseMotionEvent.state.Data;
        var e = new MouseMoveEvent(
            window,
            position,
            positionDelta,
            mouseButtonState,
            (int)mouseMotionEvent.which.Data);

        OnMouseMove(e);
    }

    private void HandleMouseButtonEvent(in SDL_MouseButtonEvent mouseButtonEvent)
    {
        var windowId = (int)mouseButtonEvent.windowID.Data;
        var isDown = (bool)mouseButtonEvent.down;

        if (!WindowsById.TryGetValue(windowId, out var window))
        {
            // NOTE: Window must be created outside of managed C# code.
            window = null!;
        }

        var mouseButton = MouseButton.Unknown;
        if (mouseButtonEvent.button == SDL_BUTTON_LEFT)
        {
            mouseButton = MouseButton.Left;
        }
        else if (mouseButtonEvent.button == SDL_BUTTON_MIDDLE)
        {
            mouseButton = MouseButton.Middle;
        }
        else if (mouseButtonEvent.button == SDL_BUTTON_RIGHT)
        {
            mouseButton = MouseButton.Right;
        }
        else if (mouseButtonEvent.button == SDL_BUTTON_X1)
        {
            mouseButton = MouseButton.X1;
        }
        else if (mouseButtonEvent.button == SDL_BUTTON_X2)
        {
            mouseButton = MouseButton.X2;
        }

        var e = new MouseButtonEvent(
            window,
            mouseButton,
            isDown,
            mouseButtonEvent.clicks,
            new Vector2(mouseButtonEvent.x, mouseButtonEvent.y),
            (int)mouseButtonEvent.which.Data);

        if (isDown)
        {
            OnMouseDown(e);
        }
        else
        {
            OnMouseUp(e);
        }
    }

    private void HandleMouseWheelEvent(in SDL_MouseWheelEvent mouseWheelEvent)
    {
        // NOTE: Without a window, it must be created outside of managed C# code.
        var window = WindowsById.GetValueOrDefault((int)mouseWheelEvent.windowID.Data)!;
        var amount = new Vector2(mouseWheelEvent.x, mouseWheelEvent.y);
        var position = new Vector2(mouseWheelEvent.mouse_x, mouseWheelEvent.mouse_y);
        OnMouseWheel(new MouseWheelEvent(window, amount, position, (int)mouseWheelEvent.which.Data));
    }

    private void HandleKeyboardEvent(SDL_KeyboardEvent keyboardEvent)
    {
        var isDown = (bool)keyboardEvent.down;
        var isRepeat = (bool)keyboardEvent.repeat;

        var windowId = (int)keyboardEvent.windowID.Data;
        if (!WindowsById.TryGetValue(windowId, out var window))
        {
            // NOTE: Window must be created outside of managed C# code.
            window = null!;
        }

        var key = (KeyboardKey)keyboardEvent.key.Data;

        // NOTE: Scancode Key is for keyboard layout independent buttons. Virtual keys are for layout dependent buttons. Both have SDL's numbers.
        var button = (KeyboardButton)keyboardEvent.scancode;

        // Before the event, so that it's already so for who handles it
        if (isDown)
        {
            _pressedButtons.Add(button);
        }
        else
        {
            _pressedButtons.Remove(button);
        }

        var e = new KeyboardEvent(
            window,
            button,
            key,
            isDown,
            isRepeat,
            (KeyboardModifiers)keyboardEvent.mod.Data,
            (int)keyboardEvent.which.Data);

        if (isDown)
        {
            OnKeyDown(e);
        }
        else
        {
            OnKeyUp(e);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static CBool OnEventWatch(void* userData, SDL_Event* e)
    {
        // NOTE: We may be on different thread than the main thread.

        var app = Current;

        var eventType = (SDL_EventType)e->type;
        switch (eventType)
        {
            case SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND:
                {
                    Interlocked.Exchange(ref app._isInBackground, true);
                    break;
                }

            case SDL_EventType.SDL_EVENT_WILL_ENTER_FOREGROUND:
                {
                    Interlocked.Exchange(ref app._isInBackground, false);
                    break;
                }

            case SDL_EventType.SDL_EVENT_WINDOW_EXPOSED:
                {
                    // NOTE: We are on the main thread.

                    var isWindowResizing = e->window.data1 == 1;
                    if (isWindowResizing && app.TestSession == null && app._inputReplay == null)
                    {
                        // NOTE: If ANY window is resizing, then we tick the WHOLE application. Perhaps it would be better
                        //  to tick only the specific window that is resizing instead.
                        _ = app.Tick(app.AdvanceTime());
                    }

                    break;
                }
        }

        // NOTE: The return value is ignored for SDL_AddEventWatch. Thus, we always return false.
        return false;
    }
}
