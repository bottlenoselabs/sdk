// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct Frustum
{
    private readonly Vector4 _left;
    private readonly Vector4 _right;
    private readonly Vector4 _bottom;
    private readonly Vector4 _top;
    private readonly Vector4 _near;
    private readonly Vector4 _far;

    public Frustum(Matrix4x4 viewProjection)
    {
        var x = new Vector4(viewProjection.M11, viewProjection.M21, viewProjection.M31, viewProjection.M41);
        var y = new Vector4(viewProjection.M12, viewProjection.M22, viewProjection.M32, viewProjection.M42);
        var z = new Vector4(viewProjection.M13, viewProjection.M23, viewProjection.M33, viewProjection.M43);
        var w = new Vector4(viewProjection.M14, viewProjection.M24, viewProjection.M34, viewProjection.M44);
        _left = w + x;
        _right = w - x;
        _bottom = w + y;
        _top = w - y;
        _near = z;
        _far = w - z;
    }

    public bool CanSee(Vector3 boundsMin, Vector3 boundsMax)
    {
        return !IsOutside(_left, boundsMin, boundsMax) &&
               !IsOutside(_right, boundsMin, boundsMax) &&
               !IsOutside(_bottom, boundsMin, boundsMax) &&
               !IsOutside(_top, boundsMin, boundsMax) &&
               !IsOutside(_near, boundsMin, boundsMax) &&
               !IsOutside(_far, boundsMin, boundsMax);
    }

    private static bool IsOutside(
        Vector4 plane,
        Vector3 boundsMin,
        Vector3 boundsMax)
    {
        var normal = plane.AsVector3();
        var isTowardsMax = Vector3.GreaterThanOrEqual(normal, Vector3.Zero);
        var innermostCorner = Vector3.ConditionalSelect(isTowardsMax, boundsMax, boundsMin);
        return Vector3.Dot(normal, innermostCorner) + plane.W < 0;
    }
}
