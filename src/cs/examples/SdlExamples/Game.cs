// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Numerics;
using bottlenoselabs.SDL;
using Microsoft.Extensions.Logging;
using SdlExamples.AsyncIO;
using SdlExamples.Audio;
using SdlExamples.Cameras;
using SdlExamples.Demo;
using SdlExamples.Input;
using SdlExamples.Misc;
using SdlExamples.More;
using SdlExamples.Pen;
using SdlExamples.Renderer;
using static bottlenoselabs.SDL.Interop;

namespace SdlExamples;

/// <summary>
///     Has the window, and shows one example at a time.
/// </summary>
internal sealed partial class Game(
    ApplicationOptions options,
    int firstExample,
    ImmutableArray<string> arguments) : Application(options)
{
    // To add an example, add it here. The categories and numbers are those of SDL's examples, which have gaps. "more" is
    // for those that aren't from SDL
    private static readonly ImmutableArray<(string Category, int Number, string Name, Func<Game, Example> Create)> AllExamples =
    [
        ("renderer", 1, nameof(Clear), game => new Clear(game)),
        ("renderer", 2, nameof(Primitives), game => new Primitives(game)),
        ("renderer", 3, nameof(Lines), game => new Lines(game)),
        ("renderer", 4, nameof(Points), game => new Points(game)),
        ("renderer", 5, nameof(Rectangles), game => new Rectangles(game)),
        ("renderer", 6, nameof(Textures), game => new Textures(game)),
        ("renderer", 7, nameof(StreamingTextures), game => new StreamingTextures(game)),
        ("renderer", 8, nameof(RotatingTextures), game => new RotatingTextures(game)),
        ("renderer", 9, nameof(ScalingTextures), game => new ScalingTextures(game)),
        ("renderer", 10, nameof(Geometry), game => new Geometry(game)),
        ("renderer", 11, nameof(ColorMods), game => new ColorMods(game)),
        ("renderer", 14, nameof(Viewport), game => new Viewport(game)),
        ("renderer", 15, nameof(ClipRectangle), game => new ClipRectangle(game)),
        ("renderer", 17, nameof(ReadPixels), game => new ReadPixels(game)),
        ("renderer", 18, nameof(DebugText), game => new DebugText(game)),
        ("renderer", 19, nameof(AffineTextures), game => new AffineTextures(game)),
        ("input", 1, nameof(JoystickPolling), game => new JoystickPolling(game)),
        ("input", 2, nameof(JoystickEvents), game => new JoystickEvents(game)),
        ("input", 3, nameof(GamepadPolling), game => new GamepadPolling(game)),
        ("input", 4, nameof(GamepadEvents), game => new GamepadEvents(game)),
        ("audio", 1, nameof(SimplePlayback), game => new SimplePlayback(game)),
        ("audio", 2, nameof(SimplePlaybackCallback), game => new SimplePlaybackCallback(game)),
        ("audio", 3, nameof(LoadWav), game => new LoadWav(game)),
        ("audio", 4, nameof(MultipleStreams), game => new MultipleStreams(game)),
        ("audio", 5, nameof(PlanarData), game => new PlanarData(game)),
        ("camera", 1, nameof(ReadAndDraw), game => new ReadAndDraw(game)),
        ("pen", 1, nameof(DrawingLines), game => new DrawingLines(game)),
        ("asyncio", 1, nameof(LoadBitmaps), game => new LoadBitmaps(game)),
        ("misc", 1, nameof(Power), game => new Power(game)),
        ("misc", 2, nameof(CopyAndPaste), game => new CopyAndPaste(game)),
        ("demo", 1, nameof(Snake), game => new Snake(game)),
        ("demo", 2, nameof(Woodeneye008), game => new Woodeneye008(game)),
        ("demo", 3, nameof(InfiniteMonkeys), game => new InfiniteMonkeys(game)),
        ("demo", 4, nameof(BytePusher), game => new BytePusher(game)),
        ("more", 1, nameof(ColorKeying), game => new ColorKeying(game)),
        ("more", 2, nameof(SpriteSheets), game => new SpriteSheets(game)),
        ("more", 3, nameof(Flipping), game => new Flipping(game)),
        ("more", 4, nameof(Blending), game => new Blending(game)),
        ("more", 5, nameof(MouseInput), game => new MouseInput(game)),
        ("more", 6, nameof(KeyInput), game => new KeyInput(game))
    ];

    private int _index = firstExample;
    private bool _hasChanged;
    private Example? _example;
    private Size _exampleWindowSize = new() { Width = Example.Width, Height = Example.Height };

    /// <summary>
    ///     Gets the names of all examples, in order.
    /// </summary>
    public static IEnumerable<string> ExampleNames => AllExamples.Select(example => example.Name);

    /// <summary>
    ///     Gets the window that the examples draw into.
    /// </summary>
    public Window Window { get; private set; } = null!;

    /// <summary>
    ///     Gets what's after the name of the first example in the command line, which is only for that one.
    /// </summary>
    public ImmutableArray<string> Arguments => _hasChanged ? [] : arguments;

    /// <summary>
    ///     Gets the process's exit code: 1 if the first example doesn't work here.
    /// </summary>
    public int ExitCode { get; private set; }

    /// <summary>
    ///     Gets the index of an example, or -1 if there's none with this name.
    /// </summary>
    public static int FindExample(string name)
    {
        for (var i = 0; i < AllExamples.Length; i++)
        {
            if (AllExamples[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Stops the example, because it doesn't work here. If it's the first one, the program ends, as SDL's do. Someone who goes through all of
    ///     them can go on with the next.
    /// </summary>
    public void FailExample()
    {
        var name = AllExamples[_index].Name;
        LogFailed(Logger, name);
        if (!_hasChanged)
        {
            ExitCode = 1;
            Exit();
            return;
        }

        _example!.OnStop();
        _example = new FailedExample(this, name);
    }

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions
        {
            Title = "SDL Examples",
            Width = Example.Width,
            Height = Example.Height,
            IsEnabledCreateRenderer = true
        };
        Window = CreateWindow(windowOptions);

        // Waits for the screen, instead of drawing frames that nobody sees
        _ = Window.Renderer!.TrySetVSyncMode(VSyncMode.EnabledEveryRefresh);
        StartExample();
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Escape)
        {
            Exit();
        }
        else if (e.Key == KeyboardKey.PageUp || (e.Key == KeyboardKey.Number1 && !_example!.UsesNumberKeys))
        {
            ChangeExample(-1);
        }
        else if (e.Key == KeyboardKey.PageDown || (e.Key == KeyboardKey.Number2 && !_example!.UsesNumberKeys))
        {
            ChangeExample(1);
        }
        else
        {
            _example!.OnKeyDown(e);
        }
    }

    protected override void OnKeyUp(in KeyboardEvent e)
    {
        _example!.OnKeyUp(e);
    }

    protected override void OnKeyboardDisconnected(int keyboardId)
    {
        _example!.OnKeyboardDisconnected(keyboardId);
    }

    protected override void OnFileDropped(in FileDropEvent e)
    {
        _example!.OnFileDropped(e);
    }

    protected override void OnMouseMove(in MouseMoveEvent e)
    {
        _example!.OnMouseMove(e);
    }

    protected override void OnMouseDown(in MouseButtonEvent e)
    {
        _example!.OnMouseDown(e);
    }

    protected override void OnMouseUp(in MouseButtonEvent e)
    {
        _example!.OnMouseUp(e);
    }

    protected override void OnMouseWheel(in MouseWheelEvent e)
    {
        _example!.OnMouseWheel(e);
    }

    protected override void OnMouseDisconnected(int mouseId)
    {
        _example!.OnMouseDisconnected(mouseId);
    }

    protected override void OnJoystickConnected(Joystick joystick)
    {
        _example!.OnJoystickConnected(joystick);
    }

    protected override void OnJoystickDisconnected(Joystick joystick)
    {
        _example!.OnJoystickDisconnected(joystick);
    }

    protected override void OnJoystickButtonDown(in JoystickButtonEvent e)
    {
        _example!.OnJoystickButtonDown(e);
    }

    protected override void OnJoystickButtonUp(in JoystickButtonEvent e)
    {
        _example!.OnJoystickButtonUp(e);
    }

    protected override void OnJoystickAxisMove(in JoystickAxisEvent e)
    {
        _example!.OnJoystickAxisMove(e);
    }

    protected override void OnJoystickHatMove(in JoystickHatEvent e)
    {
        _example!.OnJoystickHatMove(e);
    }

    protected override void OnJoystickBallMove(in JoystickBallEvent e)
    {
        _example!.OnJoystickBallMove(e);
    }

    protected override void OnJoystickBatteryChanged(in JoystickBatteryEvent e)
    {
        _example!.OnJoystickBatteryChanged(e);
    }

    protected override void OnGamepadConnected(Gamepad gamepad)
    {
        _example!.OnGamepadConnected(gamepad);
    }

    protected override void OnGamepadDisconnected(Gamepad gamepad)
    {
        _example!.OnGamepadDisconnected(gamepad);
    }

    protected override void OnGamepadButtonDown(in GamepadButtonEvent e)
    {
        _example!.OnGamepadButtonDown(e);
    }

    protected override void OnGamepadButtonUp(in GamepadButtonEvent e)
    {
        _example!.OnGamepadButtonUp(e);
    }

    protected override void OnGamepadAxisMove(in GamepadAxisEvent e)
    {
        _example!.OnGamepadAxisMove(e);
    }

    protected override void OnPenMove(in PenMoveEvent e)
    {
        _example!.OnPenMove(e);
    }

    protected override void OnPenAxisChanged(in PenAxisEvent e)
    {
        _example!.OnPenAxisChanged(e);
    }

    protected override void OnCameraApproved(Camera camera)
    {
        _example!.OnCameraApproved(camera);
    }

    protected override void OnCameraDenied(Camera camera)
    {
        _example!.OnCameraDenied(camera);
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        _example!.Time += deltaTime;
        _example.OnUpdate(deltaTime);
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        _example!.OnDraw();
    }

    protected override void OnExit()
    {
        _example?.OnStop();
        Window.Dispose();
    }

    private void ChangeExample(int step)
    {
        _index = (_index + step + AllExamples.Length) % AllExamples.Length;
        _hasChanged = true;
        StartExample();
    }

    private void StartExample()
    {
        _example?.OnStop();

        // What the last example could have changed
        var renderer = Window.Renderer!;
        renderer.ResetViewport();
        renderer.ClipRectangle = null;
        renderer.Scale = Vector2.One;
        renderer.DrawBlendMode = BlendMode.None;
        renderer.DrawColor = Rgba8U.Black;

        // When the window has another size, the renderer scales everything, with empty bars if it has another shape
        renderer.SetLogicalSize(Example.Width, Example.Height);

        // The same random numbers each time. With 0 they'd be others
        SDL_srand(1);

        var (category, number, name, create) = AllExamples[_index];
        Window.Title = $"({category} {number}) {name}";
        _example = create(this);
        SetWindowSize(_example.StartWindowSize);
        if (!_example.TryStart())
        {
            FailExample();
        }
    }

    // Only if the last example had another one, so that the window stays as the user wants it
    private void SetWindowSize(Size size)
    {
        if (size != _exampleWindowSize)
        {
            _exampleWindowSize = size;
            _ = Window.TrySetSize(size.Width, size.Height);
            _ = Window.TryCenter();
        }
    }

    [LoggerMessage(LogLevel.Error, "{Name} doesn't work here.")]
    private static partial void LogFailed(ILogger logger, string name);
}
