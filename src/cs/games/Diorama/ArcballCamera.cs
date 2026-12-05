// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Diorama;

/// <summary>
///     Looks at the model from any side. Dragging is like turning a ball that fills the window, with the model in it: from the middle to the
///     edge is half a turn, and next to the ball it rolls.
/// </summary>
internal sealed class ArcballCamera
{
    private const float DefaultDistance = 2.6f;

    // From the front, a bit from the right and from above
    private static readonly Quaternion DefaultOrientation = Quaternion.Concatenate(
        Quaternion.CreateFromAxisAngle(Vector3.UnitY, -0.6f),
        Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.54f));

    // From the model's directions to the camera's, where X is right, Y is up and Z is to the viewer
    private Quaternion _orientation = DefaultOrientation;
    private Quaternion _dragOrientation;
    private Vector3 _dragStart;
    private float _distance = DefaultDistance;

    public bool IsDragging { get; private set; }

    /// <summary>
    ///     Gets where the camera is from the model's center, where 1 is the model's radius.
    /// </summary>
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

    /// <summary>
    ///     Turns the camera. Only where the drag began and where the mouse is now matter, so going back also turns it back.
    /// </summary>
    public void Drag(Vector2 position, Size windowSize)
    {
        if (!IsDragging)
        {
            return;
        }

        // Twice the angle between the two points, as a quaternion has half of the angle that it turns by
        var point = GetPointOnBall(position, windowSize);
        var turn = new Quaternion(Vector3.Cross(_dragStart, point), Vector3.Dot(_dragStart, point));
        _orientation = Quaternion.Normalize(Quaternion.Concatenate(_dragOrientation, turn));
    }

    public void EndDrag()
    {
        IsDragging = false;
    }

    /// <summary>
    ///     Goes closer to the model, or farther away with a negative number.
    /// </summary>
    public void ZoomIn(float steps)
    {
        _distance = Math.Clamp(_distance * MathF.Pow(0.9f, steps), 0.2f, 10);
    }

    public Matrix4x4 GetView(Vector3 center, float radius)
    {
        return Matrix4x4.CreateTranslation(-center) *
               Matrix4x4.CreateFromQuaternion(_orientation) *
               Matrix4x4.CreateTranslation(0, 0, -_distance * radius);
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
