// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Paddles;

/// <summary>
///     A paddle that moves up and down along one side of the court.
/// </summary>
internal sealed class Paddle(float x, Rgba8U color)
{
    public const float Width = 16;
    public const float Height = 104;
    private const float Speed = 520; // Pixels per second
    private const float ComputerSpeed = 380; // Slower than a person, so the computer can be beaten

    // Where to meet the ball: -1 is the top end of the paddle, 1 the bottom end
    private static readonly float[] AimOffsets = [0.2f, -0.6f, 0.75f, -0.3f, 0.5f, -0.85f, 0f, 0.9f];

    public float X { get; } = x;

    public float Y { get; private set; } = (Court.Height - Height) / 2;

    public Rgba8U Color { get; } = color;

    public float CenterY => Y + (Height / 2);

    public RectangleF Bounds => new() { X = X, Y = Y, Width = Width, Height = Height };

    /// <summary>
    ///     Moves by <paramref name="direction" />: -1 is up, 1 is down, 0 stays.
    /// </summary>
    public void Move(float direction, TimeSpan deltaTime)
    {
        MoveBy(direction * Speed * (float)deltaTime.TotalSeconds);
    }

    /// <summary>
    ///     Follows the ball once it comes into this paddle's half of the court, and drifts back to the middle otherwise. Reacting
    ///     late, and moving slower than a person can, lets it miss fast balls.
    /// </summary>
    public void FollowBall(Ball ball, TimeSpan deltaTime)
    {
        var isLeft = X < Court.Width / 2;
        var isBallInThisHalf = isLeft ? ball.Position.X < Court.Width / 2 : ball.Position.X > Court.Width / 2;
        var isBallComing = isBallInThisHalf && (isLeft ? ball.Velocity.X < 0 : ball.Velocity.X > 0);
        // Meet the ball with a different part of the paddle each time, so returns go off at an angle, like a person's would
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
