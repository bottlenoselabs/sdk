// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Metropolis;

[Without<Idle>]
internal partial struct DriveSystem : ISystem
{
    public const float ClosestToCrossing = 14;

    public ReadOnlyHierarchy Hierarchy;

    public void Execute(
        Entity entity,
        ref Transform3D transform,
        ref Vehicle vehicle,
        in City city,
        in Daylight daylight,
        in FrameTime time,
        WorldChanges changes)
    {
        vehicle.Distance += vehicle.Speed * time.DeltaSeconds;
        while (vehicle.Distance >= City.Pitch)
        {
            vehicle.Distance -= City.Pitch;
            vehicle.PassCrossing(city);
        }

        vehicle.TripSecondsLeft -= time.DeltaSeconds;
        var isBetweenCrossings = vehicle.Distance > ClosestToCrossing && vehicle.Distance < City.Pitch - ClosestToCrossing;
        if (vehicle.TripSecondsLeft <= 0 && isBetweenCrossings)
        {
            var randomNumbers = vehicle.RandomNumbers;
            if (daylight.TryGetIdleSeconds(ref randomNumbers, out var idleSeconds))
            {
                vehicle.Side = City.CurbOffset;
                var idle = new Idle(idleSeconds);
                changes.Set(entity, idle);
                foreach (var wheel in Hierarchy.GetChildren(entity))
                {
                    changes.Set(wheel, idle);
                }
            }
            else
            {
                vehicle.TripSecondsLeft = Daylight.GetActiveSeconds(ref randomNumbers);
            }

            vehicle.RandomNumbers = randomNumbers;
        }

        transform = new Transform3D(vehicle.GetPlacement(city));
    }
}
