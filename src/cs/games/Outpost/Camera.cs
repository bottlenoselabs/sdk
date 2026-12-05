// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Outpost;

/// <summary>
///     The player's eyes: where they stand, walked by W, A, S and D, and which way they look, turned by Q and E, the mouse or a gamepad's
///     right stick. They can't walk through the room's walls or what's in it.
/// </summary>
internal sealed class Camera
{
    private const float EyeHeight = 1.7f;

    // Radians: a bit down at first, to see the terminal, and never quite straight up or down
    private const float StartPitch = -0.15f;
    private const float MaximumPitch = 1.4f;

    // Meters and radians per second
    private const float WalkSpeed = 3;
    private const float TurnSpeed = 1.8f;

    // How far the player's body reaches from where they stand
    private const float BodyRadius = 0.3f;

    /// <summary>
    ///     Gets where the player's eyes are.
    /// </summary>
    public Vector3 Position { get; private set; } = new(0, EyeHeight, 4.2f);

    /// <summary>
    ///     Gets how far the player has turned to the right, in radians.
    /// </summary>
    public float Yaw { get; private set; }

    /// <summary>
    ///     Gets how far the player looks up, in radians: down is less than 0.
    /// </summary>
    public float Pitch { get; private set; } = StartPitch;

    /// <summary>
    ///     Gets the rotation that turns what faces +z to face the player, such as the hologram.
    /// </summary>
    public Quaternion FacingPlayer => Quaternion.CreateFromAxisAngle(Vector3.UnitY, -Yaw);

    /// <summary>
    ///     Gets the way the player looks, level with the floor.
    /// </summary>
    public Vector3 Forward => new(MathF.Sin(Yaw), 0, -MathF.Cos(Yaw));

    /// <summary>
    ///     Gets the player's right, level with the floor.
    /// </summary>
    public Vector3 Right => new(MathF.Cos(Yaw), 0, MathF.Sin(Yaw));

    public Matrix4x4 View
    {
        get
        {
            // Up or down from the way the player looks level with the floor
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

    /// <summary>
    ///     Turns, such as by the mouse or a gamepad's stick.
    /// </summary>
    /// <param name="turn">In radians: x to the right, and y down, as the mouse and sticks go.</param>
    public void Look(Vector2 turn)
    {
        Yaw += turn.X;
        Pitch = Math.Clamp(Pitch - turn.Y, -MaximumPitch, MaximumPitch);
    }

    /// <summary>
    ///     Walks, sliding along what's in the way.
    /// </summary>
    /// <param name="direction">Where to walk: x to the right, and y forward. Each is from -1 to 1.</param>
    /// <param name="deltaTime">The time since the previous frame.</param>
    public void Walk(Vector2 direction, TimeSpan deltaTime)
    {
        if (direction == Vector2.Zero)
        {
            return;
        }

        // Diagonally isn't faster
        var walking = (Right * direction.X) + (Forward * direction.Y);
        var step = Vector3.Normalize(walking) * WalkSpeed * (float)deltaTime.TotalSeconds;
        var feet = new Vector2(Position.X + step.X, Position.Z + step.Z);
        feet = Scene.PushOutOfObstacles(feet, BodyRadius);
        Position = new Vector3(feet.X, EyeHeight, feet.Y);
    }
}
