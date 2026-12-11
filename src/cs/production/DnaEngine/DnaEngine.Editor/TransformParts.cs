// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Editor;

internal static class TransformParts
{
    private const float GimbalLockLimit = 0.9999f;

    public static Matrix4x4 Compose(
        Vector3 position,
        Quaternion rotation,
        Vector3 scale)
    {
        return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(position);
    }

    public static Matrix3x2 Compose(
        Vector2 position,
        float angle,
        Vector2 scale)
    {
        return Matrix3x2.CreateScale(scale) * Matrix3x2.CreateRotation(angle) * Matrix3x2.CreateTranslation(position);
    }

    public static void Decompose(
        Matrix3x2 matrix,
        out Vector2 position,
        out float angle,
        out Vector2 scale)
    {
        var xAxis = new Vector2(matrix.M11, matrix.M12);
        var yAxis = new Vector2(matrix.M21, matrix.M22);
        var isMirrored = matrix.GetDeterminant() < 0;
        position = matrix.Translation;
        angle = MathF.Atan2(xAxis.Y, xAxis.X);
        scale = new Vector2(xAxis.Length(), isMirrored ? -yAxis.Length() : yAxis.Length());
    }

    public static Vector3 ToAngles(Quaternion rotation)
    {
        var matrix = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(rotation));
        var pitchSine = Math.Clamp(-matrix.M32, -1, 1);
        var pitch = MathF.Asin(pitchSine);
        if (MathF.Abs(pitchSine) > GimbalLockLimit)
        {
            var lockedYaw = MathF.Atan2(-matrix.M13, matrix.M11);
            return new Vector3(pitch, lockedYaw, 0);
        }

        var yaw = MathF.Atan2(matrix.M31, matrix.M33);
        var roll = MathF.Atan2(matrix.M12, matrix.M22);
        return new Vector3(pitch, yaw, roll);
    }

    public static Quaternion FromAngles(Vector3 angles)
    {
        return Quaternion.CreateFromYawPitchRoll(angles.Y, angles.X, angles.Z);
    }
}
