// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine;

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

    private readonly EngineLoggerFactory? _engineLoggerFactory;
    private readonly LogHistoryProvider _logHistoryProvider;
    private readonly List<GpuDevice> _gpuDevices = [];
    private readonly LogLevel _sdlLogLevel;
    private readonly bool _isEnabledPoolLeakTracking;

    private readonly string? _testPipeName;

    private static readonly TimeSpan FramesCounterElapsedTime = TimeSpan.FromSeconds(1);

    private const int NotDrawnWaitMilliseconds = 16;

    public ILogger<Application> Logger { get; }

    public Platform Platform { get; internal set; }

    public NativeFileSystem FileSystem { get; }

    public Assets Assets { get; }

    public Translations Translations { get; }

    public bool IsHidden { get; }

    public bool IsTesting => _testPipeName != null;

    internal bool IsExiting => _isExiting;

    internal TestSession? TestSession { get; private set; }

    public int FramesPerSecond { get; private set; }

    protected Application(ApplicationOptions? options = null)
    {
        WatchIfCrashWatcher();
        using var defaultOptions = options == null ? new ApplicationOptions() : null;
        options ??= defaultOptions!;
        _sdlLogLevel = options.SdlLogLevel;
        _isEnabledPoolLeakTracking = options.IsEnabledPoolLeakTracking;
        _startCommands = [.. options.StartCommands];
        _testPipeName = Environment.GetEnvironmentVariable(TestProtocol.PipeNameVariable) is { Length: > 0 } pipeName ? pipeName : null;
        IsHidden = options.IsHidden || IsTesting;

        if (options.ReplayInputPath != null)
        {
            var inputReplayResult = OpenInputReplay(options.ReplayInputPath);
            if (inputReplayResult.TryGetValue(out var inputReplay))
            {
                _inputReplay = inputReplay;
            }
            else
            {
                _inputReplayError = inputReplayResult.Error;
            }
        }

        var randomSeed = _inputReplay?.Recording.RandomSeed ?? options.RandomSeed;
        Random = randomSeed == null ? new RandomNumbers() : new RandomNumbers(randomSeed.Value);

        Error? logFileError = null;
        var loggerFactory = options.LoggerFactory ?? NullLoggerFactory.Instance;
        (_product, var company, _version) = GetIdentity();
        if (options.IsEnabledLogFile ?? !IsTesting)
        {
            var logFileResult = CreateLogFile(options, _product, company, _version);
            if (logFileResult.TryGetValue(out var logFile))
            {
                _logFile = logFile;
            }
            else
            {
                logFileError = logFileResult.Error;
            }
        }

        Error? inputRecordingError = null;
        if (options.IsRecordingInput && options.ReplayInputPath == null)
        {
            var inputRecorderResult = CreateInputRecorder(options, company, _version, Random.Seed);
            if (inputRecorderResult.TryGetValue(out var inputRecorder))
            {
                _inputRecorder = inputRecorder;
            }
            else
            {
                inputRecordingError = inputRecorderResult.Error;
            }
        }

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

        _isEnabledCrashDialog = options.IsEnabledCrashDialog && !IsHidden;
        _isEnabledCrashWatcher = options.IsEnabledCrashWatcher;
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
        Memory = CreateMemory(options);
        Jobs = CreateJobs(options);
        World = new World(Jobs, _loggerFactory.CreateLogger<World>());
        FileSystem = new NativeFileSystem(_loggerFactory.CreateLogger<NativeFileSystem>(), options.IsEnabledPoolLeakTracking);
        Assets = new Assets(_loggerFactory.CreateLogger<Assets>(), options);
        Translations = new Translations(_loggerFactory.CreateLogger<Translations>(), Assets, GetPlayersLanguages);
        if (logFileError is { } logFileFailure)
        {
            LogLogFileFailed(Logger, logFileFailure.Message);
        }

        if (inputRecordingError is { } inputRecordingFailure)
        {
            LogInputRecordingFailed(Logger, inputRecordingFailure.Message);
        }

        WriteInputRecordingToLogFile();
    }

    public Result Run()
    {
        if (_inputReplayError is { } inputReplayError)
        {
            LogReplayOpenFailed(Logger, inputReplayError.Message);
            return inputReplayError;
        }

        var initializeResult = Initialize(this);
        if (initializeResult.IsError)
        {
            return initializeResult;
        }

        _mainThreadId = Environment.CurrentManagedThreadId;
        Jobs.MainThreadId = _mainThreadId;
        StartCrashWatcher();

        if (IsHidden)
        {
            _ = SDL_SetHint(SDL_HINT_MAC_BACKGROUND_APP, (CString)"1"u8);
        }
        else if (OperatingSystem.IsMacOS() && !AppContext.BaseDirectory.Contains(".app/Contents/", StringComparison.Ordinal))
        {
            _ = SDL_SetHint(SDL_HINT_MAC_BACKGROUND_APP, (CString)"0"u8);
        }

        if (IsTesting || _inputReplay != null)
        {
            _ = SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, (CString)"1"u8);
        }

        _ = SDL_SetHint(SDL_HINT_MOUSE_DPI_SCALE_CURSORS, (CString)"1"u8);
        if (Commands.IsEnabledDeveloperCommands && OperatingSystem.IsMacOS())
        {
            MetalFrameCapture.Allow();
        }

        if (!SDL_Init(SDL_INIT_VIDEO | SDL_INIT_GAMEPAD))
        {
            return Error.NativeFunctionFailed(nameof(SDL_Init));
        }

        if (!SDL_AddEventWatch(new SDL_EventFilter(&OnEventWatch), null))
        {
            return Error.NativeFunctionFailed(nameof(SDL_AddEventWatch));
        }

        WriteDisplaysToLogFile();
        Translations.MainThreadId = _mainThreadId;
        Translations.Load();
        if (_testPipeName != null)
        {
            RunTest(_testPipeName);
            return Result.Success;
        }

        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, OnSignal);
        using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnSignal);
        using var hangUp = PosixSignalRegistration.Create(PosixSignal.SIGHUP, OnSignal);
        AddOwnCommands();
        OnStart();
        RunStartCommands();
        Loop();
        OnExit();
        World.Dispose();
        Jobs.Dispose();
        DisconnectAll();
        return Result.Success;
    }

    public void Exit()
    {
        _isExiting = true;
    }

    public Result<Window> CreateWindow(WindowOptions options)
    {
        var created = Window.Create(options);
        if (created.TryGetValue(out var window) && window.Renderer != null)
        {
            WriteToLogFile($"2D renderer: \"{window.Renderer.Name}\"");
        }

        return created;
    }

    public Result<GpuDevice> CreateGpuDevice(GpuDeviceOptions? options = null)
    {
        var logger = _loggerFactory.CreateLogger<GpuDevice>();
        var created = GpuDevice.Create(logger, options, _isEnabledPoolLeakTracking);
        if (created.TryGetValue(out var device))
        {
            _gpuDevices.Add(device);
            WriteGpuDeviceToLogFile(device);
        }

        return created;
    }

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

    protected override void Dispose(bool isDisposing)
    {
        Exit();
        World.Dispose();
        Jobs.Dispose();
        Assets.Dispose();
        Memory.Dispose();
        if (_isHandlingUnhandledExceptions)
        {
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        }

        _inputReplay?.Dispose();
        _inputRecorder?.Dispose();
        _engineLoggerFactory?.Dispose();
        _logHistoryProvider.Dispose();
        StopCrashWatcher();
        _logFile?.Dispose();
    }

    protected virtual void OnStart()
    {
    }

    protected virtual void OnExit()
    {
    }

    protected virtual void OnMouseMove(in MouseMoveEvent e)
    {
    }

    protected virtual void OnMouseDown(in MouseButtonEvent e)
    {
    }

    protected virtual void OnMouseUp(in MouseButtonEvent e)
    {
    }

    protected virtual void OnMouseWheel(in MouseWheelEvent e)
    {
    }

    protected virtual void OnKeyDown(in KeyboardEvent e)
    {
    }

    protected virtual void OnKeyUp(in KeyboardEvent e)
    {
    }

    protected virtual void OnEvent(in SDL_Event e)
    {
    }

    protected virtual void OnUpdate(TimeSpan deltaTime)
    {
    }

    protected virtual void OnAssetChanged(string path)
    {
    }

    protected virtual void OnDraw(TimeSpan deltaTime)
    {
    }

    private void UploadToGpus()
    {
        foreach (var device in _gpuDevices)
        {
            if (!device.IsDisposed)
            {
                device.Uploads.UploadFrame();
            }
        }
    }

    private void StartFrameCaptures(bool isDrawing)
    {
        if (!Commands.IsEnabledDeveloperCommands || !isDrawing || _isInBackground)
        {
            return;
        }

        foreach (var device in _gpuDevices)
        {
            if (!device.IsDisposed && device.IsFrameCaptureRequested && IsAnyWindowVisible())
            {
                device.StartFrameCapture();
            }
        }
    }

    private void StopFrameCaptures()
    {
        if (!Commands.IsEnabledDeveloperCommands)
        {
            return;
        }

        foreach (var device in _gpuDevices)
        {
            if (!device.IsDisposed)
            {
                device.StopFrameCapture();
            }
        }
    }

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
        World.Dispose();
        Jobs.Dispose();
        DisconnectAll();
        TestSession = null;
    }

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
            var isDrawn = _inputReplay != null ? TickReplay(AdvanceTime(), isAtRecordedPace: true) : Tick(AdvanceTime());
            if (!isDrawn && !_isExiting && _inputReplay == null)
            {
                _ = SDL_WaitEventTimeout(null, NotDrawnWaitMilliseconds);
            }
        }
    }

    internal bool Tick(TimeSpan deltaTime)
    {
        PollEvents();
        return Update(deltaTime, isDrawing: true);
    }

    private bool Update(TimeSpan deltaTime, bool isDrawing)
    {
        _inputRecorder?.RecordFrame(deltaTime);
        Memory.BeginFrame();
        Translations.BeginFrame();
        BeginJobsFrame();
        World.BeginFrame(deltaTime);
        StartFrameCaptures(isDrawing);
        UploadToGpus();
        ReloadChangedAssets();
        OnUpdate(deltaTime);
        World.RunSystems();

        var isDrawn = isDrawing && !_isInBackground && IsAnyWindowVisible();
        if (isDrawn)
        {
            Jobs.IsDrawing = true;
            OnDraw(deltaTime);
            Jobs.IsDrawing = false;
            _renderedFramesCount++;
        }

        StopFrameCaptures();
        CalculateFramesPerSecond(deltaTime);
        return isDrawn;
    }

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

            case SDL_EventType.SDL_EVENT_LOCALE_CHANGED:
                {
                    Translations.OnPlayersLanguagesChanged();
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
            window = null!;
        }

        var key = (KeyboardKey)keyboardEvent.key.Data;

        var button = (KeyboardButton)keyboardEvent.scancode;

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
                    var isWindowResizing = e->window.data1 == 1;
                    if (isWindowResizing && app.TestSession == null && app._inputReplay == null)
                    {
                        _ = app.Tick(app.AdvanceTime());
                    }

                    break;
                }
        }

        return false;
    }
}
