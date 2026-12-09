// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Outpost;

internal sealed class Camera
{
    private const float EyeHeight = 1.7f;

    private const float StartPitch = -0.15f;
    private const float MaximumPitch = 1.4f;

    private const float WalkSpeed = 3;
    private const float TurnSpeed = 1.8f;

    private const float BodyRadius = 0.3f;

    public Vector3 Position { get; private set; } = new(0, EyeHeight, 4.2f);

    public float Yaw { get; private set; }

    public float Pitch { get; private set; } = StartPitch;

    public Quaternion FacingPlayer => Quaternion.CreateFromAxisAngle(Vector3.UnitY, -Yaw);

    public Vector3 Forward => new(MathF.Sin(Yaw), 0, -MathF.Cos(Yaw));

    public Vector3 Right => new(MathF.Cos(Yaw), 0, MathF.Sin(Yaw));

    public Matrix4x4 View
    {
        get
        {
            var lookDirection = (Forward * MathF.Cos(Pitch)) + (Vector3.UnitY * MathF.Sin(Pitch));
            return Matrix4x4.CreateLookAt(Position, Position + lookDirection, Vector3.UnitY);
        }
    }

    public static Matrix4x4 CreateProjection(float aspectRatio)
    {
        return Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 3, aspectRatio, 0.05f, 100);
    }

    public void Turn(float direction, TimeSpan deltaTime)
    {
        Yaw += direction * TurnSpeed * (float)deltaTime.TotalSeconds;
    }

    public void Look(Vector2 turn)
    {
        Yaw += turn.X;
        Pitch = Math.Clamp(Pitch - turn.Y, -MaximumPitch, MaximumPitch);
    }

    public void Walk(Vector2 direction, TimeSpan deltaTime)
    {
        if (direction == Vector2.Zero)
        {
            return;
        }

        var walking = (Right * direction.X) + (Forward * direction.Y);
        var step = Vector3.Normalize(walking) * WalkSpeed * (float)deltaTime.TotalSeconds;
        var feet = new Vector2(Position.X + step.X, Position.Z + step.Z);
        feet = Scene.PushOutOfObstacles(feet, BodyRadius);
        Position = new Vector3(feet.X, EyeHeight, feet.Y);
    }
}
