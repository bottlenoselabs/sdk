// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Paddles;

[Without<ComputerPlayer>]
internal partial struct MovePaddlesSystem : ISystem
{
    public void Execute(
        ref Position position,
        in Paddle paddle,
        in Match match,
        in FrameTime time)
    {
        if (!match.IsOver)
        {
            Paddle.MoveBy(ref position, paddle.Direction * Paddle.Speed * time.DeltaSeconds);
        }
    }
}

internal partial struct FollowBallSystem : ISystem
{
    private static readonly float[] AimOffsets = [0.2f, -0.6f, 0.75f, -0.3f, 0.5f, -0.85f, 0f, 0.9f];

    public ReadOnlyComponents<Position> Positions;
    public ReadOnlyComponents<Velocity> Velocities;
    public ReadOnlyComponents<Ball> Balls;

    public void Execute(
        ref Position position,
        in ComputerPlayer player,
        in Match match,
        in FrameTime time)
    {
        if (match.IsOver)
        {
            return;
        }

        var ballPosition = Positions.Get(player.Ball).Value;
        var ballVelocity = Velocities.Get(player.Ball).Value;
        var isLeft = position.Value.X < Court.Width / 2;
        var isBallInThisHalf = isLeft ? ballPosition.X < Court.Width / 2 : ballPosition.X > Court.Width / 2;
        var isBallComing = isBallInThisHalf && (isLeft ? ballVelocity.X < 0 : ballVelocity.X > 0);
        var aimOffset = AimOffsets[Balls.Get(player.Ball).PaddleHitCount % AimOffsets.Length] * (Paddle.Height / 2);
        var targetY = isBallComing ? ballPosition.Y + (Ball.Size / 2) - aimOffset : Court.Height / 2;
        var distance = targetY - (position.Value.Y + (Paddle.Height / 2));
        var step = Paddle.ComputerSpeed * time.DeltaSeconds;
        Paddle.MoveBy(ref position, Math.Clamp(distance, -step, step));
    }
}
