// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Metropolis;

internal partial struct DrawBoxesSystem : ISystem
{
    public JobList<BoxInstance> Visible;
    public Frustum Frustum;
    public Vector3 Eye;

    public void Execute(in WorldTransform3D transform, in Box box)
    {
        var world = transform.Matrix;
        var center = world.Translation;
        if (Vector3.DistanceSquared(center, Eye) > box.DrawDistance * box.DrawDistance)
        {
            return;
        }

        var halfSize = box.Size / 2;
        var acrossX = Vector3.Abs(new Vector3(world.M11, world.M12, world.M13)) * halfSize.X;
        var acrossY = Vector3.Abs(new Vector3(world.M21, world.M22, world.M23)) * halfSize.Y;
        var acrossZ = Vector3.Abs(new Vector3(world.M31, world.M32, world.M33)) * halfSize.Z;
        var reach = acrossX + acrossY + acrossZ;
        if (Frustum.CanSee(center - reach, center + reach))
        {
            Visible.Add(new BoxInstance(Matrix4x4.CreateScale(box.Size) * world, new Vector4(box.Color, 1)));
        }
    }
}
