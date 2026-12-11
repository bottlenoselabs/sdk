// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct Camera3D(
    float FieldOfView,
    float NearDistance,
    float FarDistance)
{
    public Camera3D()
        : this(MathF.PI / 3, 0.1f, 1000)
    {
    }

    public readonly Matrix4x4 GetViewProjection(Matrix4x4 world, float aspectRatio)
    {
        _ = Matrix4x4.Invert(world, out var view);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, aspectRatio, NearDistance, FarDistance);
        return view * projection;
    }
}
