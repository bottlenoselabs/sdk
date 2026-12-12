// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Metropolis;

internal partial struct StartDrivingSystem : ISystem
{
    public ReadOnlyHierarchy Hierarchy;

    public void Execute(
        Entity entity,
        ref Idle idle,
        ref Vehicle vehicle,
        in FrameTime time,
        WorldChanges changes)
    {
        idle.SecondsLeft -= time.DeltaSeconds;
        if (idle.SecondsLeft > 0)
        {
            return;
        }

        var randomNumbers = vehicle.RandomNumbers;
        vehicle.TripSecondsLeft = Daylight.GetActiveSeconds(ref randomNumbers);
        vehicle.RandomNumbers = randomNumbers;
        vehicle.Side = City.LaneOffset;

        changes.Remove<Idle>(entity);
        foreach (var wheel in Hierarchy.GetChildren(entity))
        {
            changes.Remove<Idle>(wheel);
        }
    }
}
