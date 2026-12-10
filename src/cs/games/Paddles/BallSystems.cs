// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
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

internal partial struct ServeSystem : ISystem
{
    public void Execute(
        ref Velocity velocity,
        in Ball ball,
        ref Match match,
        in FrameTime time)
    {
        if (match.IsOver || velocity.Value != Vector2.Zero)
        {
            return;
        }

        match.ServeCountdown -= time.DeltaTime;
        if (match.ServeCountdown <= TimeSpan.Zero)
        {
            velocity.Value = ball.GetServeVelocity(match.ServeDirection, match.ServeNumber++);
        }
    }
}

internal partial struct ScoreSystem : ISystem
{
    public void Execute(
        Entity entity,
        ref Position position,
        ref Velocity velocity,
        ref Ball ball,
        ref Match match,
        WorldChanges changes)
    {
        int direction;
        if (position.Value.X + Ball.Size < 0)
        {
            match.RightScore++;
            direction = -1;
        }
        else if (position.Value.X > Court.Width)
        {
            match.LeftScore++;
            direction = 1;
        }
        else
        {
            return;
        }

        ball.Reset(ref position, ref velocity);
        match.StartServe(direction);
        if (match.IsOver)
        {
            changes.Add<Hidden>(entity);
        }
    }
}
