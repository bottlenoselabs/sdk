// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Fireworks;

internal partial struct LaunchSystem : ISystem
{
    private const float VolleyInterval = 0.15f;

    public void Execute(
        ref Launcher launcher,
        in Gravity gravity,
        in FrameTime time,
        WorldChanges changes)
    {
        launcher.Countdown -= time.DeltaSeconds;
        if (launcher.Countdown > 0)
        {
            return;
        }

        var randomNumbers = launcher.RandomNumbers;
        var height = randomNumbers.Range(270, 490);
        var drift = randomNumbers.Range(-30, 30);
        var rocket = changes.Create();
        changes.Set(rocket, new Position(new Vector2(launcher.X, Sky.GroundY)));
        changes.Set(rocket, new Velocity(Rocket.GetLaunchVelocity(height, drift, gravity.Acceleration)));
        changes.Set(rocket, Rocket.Random(ref randomNumbers));

        if (launcher.VolleyLeft > 0)
        {
            launcher.VolleyLeft--;
            launcher.Countdown = VolleyInterval;
        }
        else
        {
            launcher.Countdown = randomNumbers.Range(0.6f, 1.5f);
        }

        launcher.RandomNumbers = randomNumbers;
    }
}
