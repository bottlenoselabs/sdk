// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Paddles;

internal sealed class Paddle(float x, Rgba8U color)
{
    public const float Width = 16;
    public const float Height = 104;
    private const float Speed = 520;
    private const float ComputerSpeed = 380;

    private static readonly float[] AimOffsets = [0.2f, -0.6f, 0.75f, -0.3f, 0.5f, -0.85f, 0f, 0.9f];

    public float X { get; } = x;

    public float Y { get; private set; } = (Court.Height - Height) / 2;

    public Rgba8U Color { get; } = color;

    public float CenterY => Y + (Height / 2);

    public RectangleF Bounds => new() { X = X, Y = Y, Width = Width, Height = Height };

    public void Move(float direction, TimeSpan deltaTime)
    {
        MoveBy(direction * Speed * (float)deltaTime.TotalSeconds);
    }

    public void FollowBall(Ball ball, TimeSpan deltaTime)
    {
        var isLeft = X < Court.Width / 2;
        var isBallInThisHalf = isLeft ? ball.Position.X < Court.Width / 2 : ball.Position.X > Court.Width / 2;
        var isBallComing = isBallInThisHalf && (isLeft ? ball.Velocity.X < 0 : ball.Velocity.X > 0);
        var aimOffset = AimOffsets[ball.PaddleHitCount % AimOffsets.Length] * (Height / 2);
        var targetY = isBallComing ? ball.Position.Y + (Ball.Size / 2) - aimOffset : Court.Height / 2;
        var distance = targetY - CenterY;
        var step = ComputerSpeed * (float)deltaTime.TotalSeconds;
        MoveBy(Math.Clamp(distance, -step, step));
    }

    public void Reset()
    {
        Y = (Court.Height - Height) / 2;
    }

    private void MoveBy(float distance)
    {
        Y = Math.Clamp(Y + distance, Court.WallThickness, Court.Height - Court.WallThickness - Height);
    }
}
