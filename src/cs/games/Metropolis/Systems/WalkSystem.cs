// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Metropolis;

[Without<Idle>]
internal partial struct WalkSystem : ISystem
{
    public void Execute(
        Entity entity,
        ref Transform3D transform,
        ref Pedestrian pedestrian,
        in City city,
        in Daylight daylight,
        in FrameTime time,
        WorldChanges changes)
    {
        pedestrian.Walk(time.DeltaSeconds);
        transform = new Transform3D(Matrix4x4.CreateTranslation(pedestrian.GetPosition(city)));

        pedestrian.WalkSecondsLeft -= time.DeltaSeconds;
        if (pedestrian.WalkSecondsLeft > 0)
        {
            return;
        }

        var randomNumbers = pedestrian.RandomNumbers;
        if (daylight.TryGetIdleSeconds(ref randomNumbers, out var idleSeconds))
        {
            changes.Set(entity, new Idle(idleSeconds));
        }
        else
        {
            pedestrian.WalkSecondsLeft = Daylight.GetActiveSeconds(ref randomNumbers);
        }

        pedestrian.RandomNumbers = randomNumbers;
    }
}
