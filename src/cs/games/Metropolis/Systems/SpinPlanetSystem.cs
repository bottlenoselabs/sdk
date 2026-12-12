// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Metropolis;

internal partial struct SpinPlanetSystem : ISystem
{
    public void Execute(
        ref Transform3D transform,
        ref Planet planet,
        in FrameTime time)
    {
        planet.Angle = (planet.Angle + (planet.RadiansPerSecond * time.DeltaSeconds)) % MathF.Tau;
        transform = new Transform3D(Matrix4x4.CreateRotationY(planet.Angle));
    }
}
