// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Fireworks;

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
