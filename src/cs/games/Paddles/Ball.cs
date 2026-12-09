// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Paddles;

internal sealed class Ball
{
    public const float Size = 14;
    private const float ServeSpeed = 380;
    private const float SpeedUpPerHit = 28;
    private const float MaximumSpeed = 1000;
    private const float MaximumBounceAngle = MathF.PI / 3;

    private float _speed = ServeSpeed;

    public Vector2 Position { get; private set; }

    public Vector2 Velocity { get; private set; }

    public int PaddleHitCount { get; private set; }

    public bool IsMoving => Velocity != Vector2.Zero;

    public RectangleF Bounds => new() { X = Position.X, Y = Position.Y, Width = Size, Height = Size };

    public void Reset()
    {
        Position = new Vector2((Court.Width - Size) / 2, (Court.Height - Size) / 2);
        Velocity = Vector2.Zero;
        _speed = ServeSpeed;
    }

    public void Serve(int direction, int serveNumber)
    {
        var angle = (serveNumber % 2 == 0 ? 1 : -1) * MathF.PI / 12;
        Velocity = new Vector2(direction * MathF.Cos(angle), MathF.Sin(angle)) * _speed;
    }

    public void Update(
        TimeSpan deltaTime,
        Paddle left,
        Paddle right)
    {
        Position += Velocity * (float)deltaTime.TotalSeconds;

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
        var offset = Math.Clamp((Position.Y + (Size / 2) - paddle.CenterY) / ((Paddle.Height + Size) / 2), -1, 1);
        var angle = offset * MaximumBounceAngle;
        _speed = MathF.Min(_speed + SpeedUpPerHit, MaximumSpeed);
        PaddleHitCount++;
        Velocity = new Vector2(direction * MathF.Cos(angle), MathF.Sin(angle)) * _speed;
    }
}
