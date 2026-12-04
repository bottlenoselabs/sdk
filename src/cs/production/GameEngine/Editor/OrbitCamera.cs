// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.GameEngine.Editor;

// Looks at the middle of a model from around it, as near as makes all of it visible until the user zooms
internal sealed class OrbitCamera
{
    private const float FieldOfView = 0.8f;
    private const float RadiansPerUnit = 0.01f;
    private const float MaximumPitch = 1.55f; // Just under a quarter turn: straight above, there's no up

    public float Yaw { get; private set; }

    public float Pitch { get; private set; }

    public float Zoom { get; private set; }

    public OrbitCamera()
    {
        Reset();
    }

    public void Reset()
    {
        Yaw = 0.6f;
        Pitch = 0.4f;
        Zoom = 1;
    }

    // The model follows the mouse: dragging right turns its front to the right
    public void Turn(Vector2 drag)
    {
        Yaw = MathF.IEEERemainder(Yaw - (drag.X * RadiansPerUnit), MathF.Tau);
        Pitch = Math.Clamp(Pitch + (drag.Y * RadiansPerUnit), -MaximumPitch, MaximumPitch);
    }

    public void ZoomIn(float steps)
    {
        Zoom = Math.Clamp(Zoom * MathF.Pow(1.1f, steps), 0.1f, 20);
    }

    public Vector3 GetPosition(
        Vector3 boundsMin,
        Vector3 boundsMax,
        float aspectRatio)
    {
        var direction = new Vector3(MathF.Sin(Yaw) * MathF.Cos(Pitch), MathF.Sin(Pitch), MathF.Cos(Yaw) * MathF.Cos(Pitch));
        // A tall image shows less to the sides than up and down
        var halfAngle = MathF.Atan(MathF.Tan(FieldOfView / 2) * Math.Min(aspectRatio, 1));
        return GetCenter(boundsMin, boundsMax) + (direction * (GetRadius(boundsMin, boundsMax) / MathF.Sin(halfAngle) / Zoom));
    }

    public Matrix4x4 GetViewProjection(
        Vector3 boundsMin,
        Vector3 boundsMax,
        float aspectRatio)
    {
        var center = GetCenter(boundsMin, boundsMax);
        var radius = GetRadius(boundsMin, boundsMax);
        var position = GetPosition(boundsMin, boundsMax, aspectRatio);
        var distance = Vector3.Distance(position, center);
        // Animations can go outside of the bounds, which are of the model at rest
        var near = Math.Max(distance - (radius * 3), distance * 0.01f);
        return Matrix4x4.CreateLookAt(position, center, Vector3.UnitY) *
               Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, aspectRatio, near, distance + (radius * 3));
    }

    private static Vector3 GetCenter(Vector3 boundsMin, Vector3 boundsMax)
    {
        return (boundsMin + boundsMax) / 2;
    }

    private static float GetRadius(Vector3 boundsMin, Vector3 boundsMax)
    {
        return Math.Max(Vector3.Distance(boundsMin, boundsMax) / 2, 0.001f);
    }
}
