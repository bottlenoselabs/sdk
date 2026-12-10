// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Paddles;

internal partial struct MoveBallSystem : ISystem
{
    public Entity LeftPaddle;
    public Entity RightPaddle;
    public ReadOnlyComponents<Position> Positions;

    public void Execute(
        ref Position position,
        ref Velocity velocity,
        ref Ball ball,
        in FrameTime time)
    {
        position.Value += velocity.Value * time.DeltaSeconds;

        if (position.Value.Y < Court.WallThickness)
        {
            position.Value = position.Value with { Y = Court.WallThickness };
            velocity.Value = velocity.Value with { Y = MathF.Abs(velocity.Value.Y) };
        }
        else if (position.Value.Y > Court.Height - Court.WallThickness - Ball.Size)
        {
            position.Value = position.Value with { Y = Court.Height - Court.WallThickness - Ball.Size };
            velocity.Value = velocity.Value with { Y = -MathF.Abs(velocity.Value.Y) };
        }

        var left = Positions.Get(LeftPaddle).Value;
        var right = Positions.Get(RightPaddle).Value;
        if (velocity.Value.X < 0 && Ball.Overlaps(position.Value, left))
        {
            position.Value = position.Value with { X = left.X + Paddle.Width };
            velocity.Value = ball.BounceOff(position.Value, left, direction: 1);
        }
        else if (velocity.Value.X > 0 && Ball.Overlaps(position.Value, right))
        {
            position.Value = position.Value with { X = right.X - Ball.Size };
            velocity.Value = ball.BounceOff(position.Value, right, direction: -1);
        }
    }
}
