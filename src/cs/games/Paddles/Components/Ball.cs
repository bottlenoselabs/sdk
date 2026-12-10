// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Paddles;

internal record struct Ball(float Speed, int PaddleHitCount)
{
    public const float Size = 14;
    public const float ServeSpeed = 380;
    private const float SpeedUpPerHit = 28;
    private const float MaximumSpeed = 1000;
    private const float MaximumBounceAngle = MathF.PI / 3;

    public static readonly Vector2 StartPosition = new((Court.Width - Size) / 2, (Court.Height - Size) / 2);

    public void Reset(ref Position position, ref Velocity velocity)
    {
        position.Value = StartPosition;
        velocity.Value = Vector2.Zero;
        Speed = ServeSpeed;
    }

    public readonly Vector2 GetServeVelocity(int direction, int serveNumber)
    {
        var angle = (serveNumber % 2 == 0 ? 1 : -1) * MathF.PI / 12;
        return new Vector2(direction * MathF.Cos(angle), MathF.Sin(angle)) * Speed;
    }

    public static bool Overlaps(Vector2 position, Vector2 paddlePosition)
    {
        return position.X < paddlePosition.X + Paddle.Width && position.X + Size > paddlePosition.X &&
               position.Y < paddlePosition.Y + Paddle.Height && position.Y + Size > paddlePosition.Y;
    }

    public Vector2 BounceOff(
        Vector2 position,
        Vector2 paddlePosition,
        int direction)
    {
        var paddleCenterY = paddlePosition.Y + (Paddle.Height / 2);
        var offset = Math.Clamp((position.Y + (Size / 2) - paddleCenterY) / ((Paddle.Height + Size) / 2), -1, 1);
        var angle = offset * MaximumBounceAngle;
        Speed = MathF.Min(Speed + SpeedUpPerHit, MaximumSpeed);
        PaddleHitCount++;
        return new Vector2(direction * MathF.Cos(angle), MathF.Sin(angle)) * Speed;
    }
}
