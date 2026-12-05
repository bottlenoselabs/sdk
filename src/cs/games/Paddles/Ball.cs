// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Paddles;

/// <summary>
///     The ball: bounces off the walls, and off the paddles at an angle that depends on where it hits.
/// </summary>
internal sealed class Ball
{
    public const float Size = 14;
    private const float ServeSpeed = 380; // Pixels per second
    private const float SpeedUpPerHit = 28;
    private const float MaximumSpeed = 1000;
    private const float MaximumBounceAngle = MathF.PI / 3; // 60°, at the very end of a paddle

    private float _speed = ServeSpeed;

    public Vector2 Position { get; private set; }

    public Vector2 Velocity { get; private set; }

    /// <summary>
    ///     Gets how many times the ball has bounced off a paddle.
    /// </summary>
    public int PaddleHitCount { get; private set; }

    public bool IsMoving => Velocity != Vector2.Zero;

    public RectangleF Bounds => new() { X = Position.X, Y = Position.Y, Width = Size, Height = Size };

    /// <summary>
    ///     Puts the ball in the middle, not moving.
    /// </summary>
    public void Reset()
    {
        Position = new Vector2((Court.Width - Size) / 2, (Court.Height - Size) / 2);
        Velocity = Vector2.Zero;
        _speed = ServeSpeed;
    }

    /// <summary>
    ///     Starts moving towards the left (-1) or right (1) side, a little up or down so serves differ.
    /// </summary>
    public void Serve(int direction, int serveNumber)
    {
        var angle = (serveNumber % 2 == 0 ? 1 : -1) * MathF.PI / 12; // 15°
        Velocity = new Vector2(direction * MathF.Cos(angle), MathF.Sin(angle)) * _speed;
    }

    public void Update(
        TimeSpan deltaTime,
        Paddle left,
        Paddle right)
    {
        Position += Velocity * (float)deltaTime.TotalSeconds;

        // Walls
        if (Position.Y < Court.WallThickness)
        {
            Position = Position with { Y = Court.WallThickness };
            Velocity = Velocity with { Y = MathF.Abs(Velocity.Y) };
        }
        else if (Position.Y > Court.Height - Court.WallThickness - Size)
        {
            Position = Position with { Y = Court.Height - Court.WallThickness - Size };
            Velocity = Velocity with { Y = -MathF.Abs(Velocity.Y) };
        }

        // Paddles: only the one the ball moves towards, so it can't get stuck inside a paddle
        if (Velocity.X < 0 && Overlaps(left))
        {
            Position = Position with { X = left.X + Paddle.Width };
            BounceOff(left, direction: 1);
        }
        else if (Velocity.X > 0 && Overlaps(right))
        {
            Position = Position with { X = right.X - Size };
            BounceOff(right, direction: -1);
        }
    }

    private bool Overlaps(Paddle paddle)
    {
        return Position.X < paddle.X + Paddle.Width && Position.X + Size > paddle.X &&
               Position.Y < paddle.Y + Paddle.Height && Position.Y + Size > paddle.Y;
    }

    private void BounceOff(Paddle paddle, int direction)
    {
        // -1 at the top end of the paddle, 0 in the middle, 1 at the bottom end
        var offset = Math.Clamp((Position.Y + (Size / 2) - paddle.CenterY) / ((Paddle.Height + Size) / 2), -1, 1);
        var angle = offset * MaximumBounceAngle;
        _speed = MathF.Min(_speed + SpeedUpPerHit, MaximumSpeed);
        PaddleHitCount++;
        Velocity = new Vector2(direction * MathF.Cos(angle), MathF.Sin(angle)) * _speed;
    }
}
