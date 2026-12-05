using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace MyGame;

/// <summary>
///     The game: SDL calls <see cref="OnUpdate" /> and then <see cref="OnDraw" /> once per frame until the window is closed.
/// </summary>
internal sealed class Game(ApplicationOptions options) : Application(options)
{
    private const float SquareSize = 64;
    private const float SquareSpeed = 240; // Pixels per second

    private Window _window = null!;
    private Vector2 _squarePosition;
    private Vector2 _squareVelocity = new(SquareSpeed, SquareSpeed);

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions { Title = "MyGame", IsEnabledCreateRenderer = true };
        _window = CreateWindow(windowOptions);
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
        // Move the square, and bounce it off the edges of the window
        _squarePosition += _squareVelocity * (float)deltaTime.TotalSeconds;
        var maximum = new Vector2(_window.Size.Width - SquareSize, _window.Size.Height - SquareSize);
        if (_squarePosition.X < 0 || _squarePosition.X > maximum.X)
        {
            _squareVelocity.X = -_squareVelocity.X;
        }

        if (_squarePosition.Y < 0 || _squarePosition.Y > maximum.Y)
        {
            _squareVelocity.Y = -_squareVelocity.Y;
        }

        _squarePosition = Vector2.Clamp(_squarePosition, Vector2.Zero, Vector2.Max(maximum, Vector2.Zero));
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        var renderer = _window.Renderer!;
        renderer.DrawColor = Rgba8U.CornflowerBlue;
        renderer.Clear();
        renderer.DrawColor = Rgba8U.White;
        renderer.RenderRectangleFill(new RectangleF
        {
            X = _squarePosition.X,
            Y = _squarePosition.Y,
            Width = SquareSize,
            Height = SquareSize
        });
        renderer.Present();
    }

    protected override void OnExit()
    {
        _window.Dispose();
    }
}
