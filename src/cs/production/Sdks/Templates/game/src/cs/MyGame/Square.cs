using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace MyGame;

internal record struct Position(Vector2 Value);

internal record struct Velocity(Vector2 Value);

internal readonly record struct Square(float Size, Rgba8U Color);

[Singleton]
internal readonly record struct WindowSize(Vector2 Value);

internal partial struct MoveSystem : ISystem
{
    public void Execute(
        ref Position position,
        in Velocity velocity,
        in FrameTime time)
    {
        position.Value += velocity.Value * time.DeltaSeconds;
    }
}

internal partial struct BounceSystem : ISystem
{
    public void Execute(
        ref Position position,
        ref Velocity velocity,
        in Square square,
        in WindowSize windowSize)
    {
        var maximum = windowSize.Value - new Vector2(square.Size);
        if (position.Value.X < 0 || position.Value.X > maximum.X)
        {
            velocity.Value = velocity.Value with { X = -velocity.Value.X };
        }

        if (position.Value.Y < 0 || position.Value.Y > maximum.Y)
        {
            velocity.Value = velocity.Value with { Y = -velocity.Value.Y };
        }

        position.Value = Vector2.Clamp(position.Value, Vector2.Zero, Vector2.Max(maximum, Vector2.Zero));
    }
}

internal partial struct DrawSquaresSystem : ISystem
{
    public Renderer2D Renderer;

    public void Execute(in Position position, in Square square)
    {
        Renderer.DrawColor = square.Color;
        Renderer.RenderRectangleFill(new RectangleF
        {
            X = position.Value.X,
            Y = position.Value.Y,
            Width = square.Size,
            Height = square.Size
        });
    }
}
