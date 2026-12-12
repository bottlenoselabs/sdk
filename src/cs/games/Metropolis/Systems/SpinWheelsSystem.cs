// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Metropolis;

[Without<Idle>]
internal partial struct SpinWheelsSystem : ISystem
{
    public ReadOnlyComponents<Vehicle> Vehicles;

    public void Execute(
        ref Transform3D transform,
        ref Wheel wheel,
        in Parent parent,
        in FrameTime time)
    {
        var speed = Vehicles.Get(parent.Value).Speed;
        var turned = speed / wheel.Radius * time.DeltaSeconds;
        wheel.Angle = (wheel.Angle + turned) % MathF.Tau;
        transform = new Transform3D(Matrix4x4.CreateRotationX(-wheel.Angle) with { Translation = wheel.Offset });
    }
}
