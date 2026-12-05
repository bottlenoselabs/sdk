// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Numerics;
using bottlenoselabs.DnaEngine;
using Examples.SDL.AsyncIO;
using Examples.SDL.Audio;
using Examples.SDL.Cameras;
using Examples.SDL.Demo;
using Examples.SDL.Input;
using Examples.SDL.Misc;
using Examples.SDL.Pen;
using Examples.SDL.Renderer;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL;

/// <summary>
///     Has the window with its 2D renderer, and the list of examples.
/// </summary>
internal sealed class Game(
    ApplicationOptions options,
    int firstExample,
    ImmutableArray<string> arguments) : ExampleGame<Game>(options, AllExamples, firstExample, arguments)
{
    // To add an example, add it here. The categories and numbers are those of SDL's examples, which have gaps
    public static readonly ImmutableArray<ExampleInfo<Game>> AllExamples =
    [
        new("renderer", 1, nameof(Clear), game => new Clear(game)),
        new("renderer", 2, nameof(Primitives), game => new Primitives(game)),
        new("renderer", 3, nameof(Lines), game => new Lines(game)),
        new("renderer", 4, nameof(Points), game => new Points(game)),
        new("renderer", 5, nameof(Rectangles), game => new Rectangles(game)),
        new("renderer", 6, nameof(Textures), game => new Textures(game)),
        new("renderer", 7, nameof(StreamingTextures), game => new StreamingTextures(game)),
        new("renderer", 8, nameof(RotatingTextures), game => new RotatingTextures(game)),
        new("renderer", 9, nameof(ScalingTextures), game => new ScalingTextures(game)),
        new("renderer", 10, nameof(Geometry), game => new Geometry(game)),
        new("renderer", 11, nameof(ColorMods), game => new ColorMods(game)),
        new("renderer", 14, nameof(Viewport), game => new Viewport(game)),
        new("renderer", 15, nameof(ClipRectangle), game => new ClipRectangle(game)),
        new("renderer", 17, nameof(ReadPixels), game => new ReadPixels(game)),
        new("renderer", 18, nameof(DebugText), game => new DebugText(game)),
        new("renderer", 19, nameof(AffineTextures), game => new AffineTextures(game)),
        new("input", 1, nameof(JoystickPolling), game => new JoystickPolling(game)),
        new("input", 2, nameof(JoystickEvents), game => new JoystickEvents(game)),
        new("input", 3, nameof(GamepadPolling), game => new GamepadPolling(game)),
        new("input", 4, nameof(GamepadEvents), game => new GamepadEvents(game)),
        new("audio", 1, nameof(SimplePlayback), game => new SimplePlayback(game)),
        new("audio", 2, nameof(SimplePlaybackCallback), game => new SimplePlaybackCallback(game)),
        new("audio", 3, nameof(LoadWav), game => new LoadWav(game)),
        new("audio", 4, nameof(MultipleStreams), game => new MultipleStreams(game)),
        new("audio", 5, nameof(PlanarData), game => new PlanarData(game)),
        new("camera", 1, nameof(ReadAndDraw), game => new ReadAndDraw(game)),
        new("pen", 1, nameof(DrawingLines), game => new DrawingLines(game)),
        new("asyncio", 1, nameof(LoadBitmaps), game => new LoadBitmaps(game)),
        new("misc", 1, nameof(Power), game => new Power(game)),
        new("misc", 2, nameof(CopyAndPaste), game => new CopyAndPaste(game)),
        new("demo", 1, nameof(Snake), game => new Snake(game)),
        new("demo", 2, nameof(Woodeneye008), game => new Woodeneye008(game)),
        new("demo", 3, nameof(InfiniteMonkeys), game => new InfiniteMonkeys(game)),
        new("demo", 4, nameof(BytePusher), game => new BytePusher(game))
    ];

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

    protected override void OnExampleStarting()
    {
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
    }

    protected override Example CreateFailedExample(string name)
    {
        return new FailedExample(this, name);
    }
}
