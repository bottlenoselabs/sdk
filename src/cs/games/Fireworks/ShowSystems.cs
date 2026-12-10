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

internal partial struct StartFinaleSystem : ISystem
{
    private const int RocketsEach = 4;

    public void Execute(ref Launcher launcher)
    {
        launcher.VolleyLeft += RocketsEach - 1;
        launcher.Countdown = 0;
    }
}

internal partial struct BurstSystem : ISystem
{
    private const float SparkSpeed = 230;
    private const float SparkDrag = 1.2f;

    public void Execute(
        Entity entity,
        in Position position,
        in Velocity velocity,
        in Rocket rocket,
        WorldChanges changes)
    {
        var isRising = velocity.Value.Y < 0;
        if (isRising)
        {
            return;
        }

        changes.Destroy(entity);
        var randomNumbers = RandomNumbers.FromSeed(rocket.Seed);
        var burst = changes.Create();
        changes.Set(burst, new Burst(rocket.Color, Age: 0, Duration: randomNumbers.Range(1.6f, 2.4f)));

        var ringTilt = randomNumbers.Range(0.3f, 1);
        for (var i = 0; i < rocket.SparkCount; i++)
        {
            var direction = rocket.IsRing ? GetRingDirection(ref randomNumbers, ringTilt) : GetSphereDirection(ref randomNumbers);
            var speed = SparkSpeed * randomNumbers.Range(0.9f, 1.05f);
            var spark = changes.Create();
            changes.Set(spark, position);
            changes.Set(spark, new Velocity(velocity.Value + (direction * speed)));
            changes.Set(spark, new Drag(SparkDrag));
            changes.SetParent(spark, burst);
        }
    }

    private static Vector2 GetSphereDirection(ref RandomNumbers randomNumbers)
    {
        var angle = randomNumbers.Range(0, MathF.Tau);
        var depth = randomNumbers.Range(-1, 1);
        var radiusAcrossTheSky = MathF.Sqrt(1 - (depth * depth));
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radiusAcrossTheSky;
    }

    private static Vector2 GetRingDirection(ref RandomNumbers randomNumbers, float tilt)
    {
        var angle = randomNumbers.Range(0, MathF.Tau);
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle) * tilt);
    }
}

internal partial struct FadeSystem : ISystem
{
    public void Execute(
        Entity entity,
        ref Burst burst,
        in FrameTime time,
        WorldChanges changes)
    {
        burst.Age += time.DeltaSeconds;
        if (burst.Age >= burst.Duration)
        {
            changes.Destroy(entity);
        }
    }
}
