// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Metropolis;

internal partial struct StartWalkingSystem : ISystem
{
    public void Execute(
        Entity entity,
        ref Idle idle,
        ref Pedestrian pedestrian,
        in FrameTime time,
        WorldChanges changes)
    {
        idle.SecondsLeft -= time.DeltaSeconds;
        if (idle.SecondsLeft > 0)
        {
            return;
        }

        var randomNumbers = pedestrian.RandomNumbers;
        pedestrian.WalkSecondsLeft = Daylight.GetActiveSeconds(ref randomNumbers);
        pedestrian.RandomNumbers = randomNumbers;
        changes.Remove<Idle>(entity);
    }
}
