using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace MyGame;

internal sealed class Game(ApplicationOptions options) : Application(options)
{
    private Window _window = null!;

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions { Title = "MyGame", IsEnabledCreateRenderer = true };
        if (!CreateWindow(windowOptions).TryGetValue(out var window))
        {
            Exit();
            return;
        }

        _window = window;

        _ = World.Create(new Position(Vector2.Zero), new Velocity(new Vector2(240, 240)), new Square(64, Rgba8U.White));
        World.AddSystem(new MoveSystem());
        World.AddSystem(new BounceSystem());
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Escape)
        {
            Exit();
        }
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        World.SetSingleton(new WindowSize(new Vector2(_window.Size.Width, _window.Size.Height)));
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        var renderer = _window.Renderer!;
        renderer.DrawColor = Rgba8U.CornflowerBlue;
        renderer.Clear();
        World.Run(new DrawSquaresSystem { Renderer = renderer });
        renderer.Present();
    }

    protected override void OnExit()
    {
        _window?.Dispose();
    }
}
