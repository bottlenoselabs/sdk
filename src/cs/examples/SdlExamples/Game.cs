// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Numerics;
using bottlenoselabs.SDL;
using Microsoft.Extensions.Logging;
using SdlExamples.Renderer;
using static bottlenoselabs.SDL.Interop;

namespace SdlExamples;

/// <summary>
///     Has the window, and shows one example at a time.
/// </summary>
internal sealed partial class Game(ApplicationOptions options, int firstExample) : Application(options)
{
    // To add an example, add it here. The categories and numbers are those of SDL's examples, which have gaps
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
        ("renderer", 19, nameof(AffineTextures), game => new AffineTextures(game))
    ];

    private int _index = firstExample;
    private Example? _example;

    /// <summary>
    ///     Gets the names of all examples, in order.
    /// </summary>
    public static IEnumerable<string> ExampleNames => AllExamples.Select(example => example.Name);

    /// <summary>
    ///     Gets the window that the examples draw into.
    /// </summary>
    public Window Window { get; private set; } = null!;

    /// <summary>
    ///     Gets the process's exit code: 1 if an example couldn't start.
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

        // When the window has another size, the renderer scales everything, with empty bars if it has another shape
        Window.Renderer.SetLogicalSize(Example.Width, Example.Height);
        StartExample();
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Escape)
        {
            Exit();
        }
        else if (e.Key is KeyboardKey.Number1 or KeyboardKey.Number2)
        {
            var step = e.Key == KeyboardKey.Number1 ? -1 : 1;
            _index = (_index + step + AllExamples.Length) % AllExamples.Length;
            StartExample();
        }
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

    private void StartExample()
    {
        _example?.OnStop();

        // What the last example could have changed
        var renderer = Window.Renderer!;
        renderer.ResetViewport();
        renderer.ClipRectangle = null;
        renderer.Scale = Vector2.One;

        // The same random numbers each time. With 0 they'd be others
        SDL_srand(1);

        var (category, number, name, create) = AllExamples[_index];
        Window.Title = $"({category} {number}) {name}";
        _example = create(this);
        if (!_example.TryStart())
        {
            LogCouldNotStart(Logger, name);
            ExitCode = 1;
            Exit();
        }
    }

    [LoggerMessage(LogLevel.Error, "{Name} couldn't start.")]
    private static partial void LogCouldNotStart(ILogger logger, string name);
}
