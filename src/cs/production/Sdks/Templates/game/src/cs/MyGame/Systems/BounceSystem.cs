using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace MyGame;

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
