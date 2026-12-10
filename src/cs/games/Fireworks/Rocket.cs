// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Fireworks;

internal readonly record struct Rocket(
    Vector3 Color,
    int SparkCount,
    bool IsRing,
    uint Seed)
{
    private static readonly Vector3[] Colors =
    [
        new(1, 0.78f, 0.3f),
        new(1, 0.3f, 0.25f),
        new(0.35f, 1, 0.5f),
        new(0.35f, 0.6f, 1),
        new(0.8f, 0.45f, 1),
        new(0.9f, 0.92f, 1)
    ];

    public static Rocket Random(ref RandomNumbers randomNumbers)
    {
        var color = Colors[(int)(randomNumbers.Next() * Colors.Length)];
        var isRing = randomNumbers.Next() < 0.2f;
        var sparkCount = (int)randomNumbers.Range(150, 400);
        return new Rocket(color, isRing ? sparkCount / 2 : sparkCount, isRing, randomNumbers.NextSeed());
    }

    public static Vector2 GetLaunchVelocity(
        float height,
        float drift,
        Vector2 gravity)
    {
        var upwardSpeed = MathF.Sqrt(2 * gravity.Y * height);
        return new Vector2(drift, -upwardSpeed);
    }
}
