// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Diorama;

internal sealed class ArcballCamera
{
    private const float DefaultDistance = 2.6f;

    private static readonly Quaternion DefaultOrientation = Quaternion.Concatenate(
        Quaternion.CreateFromAxisAngle(Vector3.UnitY, -0.6f),
        Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.54f));

    private Quaternion _orientation = DefaultOrientation;
    private Quaternion _dragOrientation;
    private Vector3 _dragStart;
    private float _distance = DefaultDistance;

    public bool IsDragging { get; private set; }

    public Vector3 Offset => Vector3.Transform(new Vector3(0, 0, _distance), Quaternion.Conjugate(_orientation));

    public void Reset()
    {
        _orientation = DefaultOrientation;
        _distance = DefaultDistance;
        IsDragging = false;
    }

    public void BeginDrag(Vector2 position, Size windowSize)
    {
        _dragStart = GetPointOnBall(position, windowSize);
        _dragOrientation = _orientation;
        IsDragging = true;
    }

    public void Drag(Vector2 position, Size windowSize)
    {
        if (!IsDragging)
        {
            return;
        }

        var point = GetPointOnBall(position, windowSize);
        var turn = new Quaternion(Vector3.Cross(_dragStart, point), Vector3.Dot(_dragStart, point));
        _orientation = Quaternion.Normalize(Quaternion.Concatenate(_dragOrientation, turn));
    }

    public void EndDrag()
    {
        IsDragging = false;
    }

    public void ZoomIn(float steps)
    {
        _distance = Math.Clamp(_distance * MathF.Pow(0.9f, steps), 0.2f, 10);
    }

    public Matrix4x4 GetWorld(Vector3 center, float radius)
    {
        return Matrix4x4.CreateTranslation(0, 0, _distance * radius) *
               Matrix4x4.CreateFromQuaternion(Quaternion.Conjugate(_orientation)) *
               Matrix4x4.CreateTranslation(center);
    }

    private static Vector3 GetPointOnBall(Vector2 position, Size windowSize)
    {
        var size = new Vector2(windowSize.Width, windowSize.Height);
        var point = (position - (size / 2)) / (Math.Max(Math.Min(size.X, size.Y), 1) / 2);
        point.Y = -point.Y;
        var lengthSquared = point.LengthSquared();
        return lengthSquared < 1
            ? new Vector3(point, MathF.Sqrt(1 - lengthSquared))
            : new Vector3(Vector2.Normalize(point), 0);
    }
}
