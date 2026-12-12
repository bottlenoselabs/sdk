// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Metropolis;

[Singleton]
internal readonly record struct Daylight(float Hour)
{
    private const float ShortestSeconds = 10;
    private const float LongestSeconds = 30;
    private const float LongerIdleAtNight = 4;

    public float SunHeight => MathF.Sin((Hour - 6) / 24 * MathF.Tau);

    public float Activity => 0.5f + (0.45f * SunHeight);

    public float ActiveShare
    {
        get
        {
            const float middleSeconds = (ShortestSeconds + LongestSeconds) / 2;
            var activeSeconds = middleSeconds / (1 - Activity);
            var idleSeconds = middleSeconds * (1 + (LongerIdleAtNight * (1 - Activity)));
            return activeSeconds / (activeSeconds + idleSeconds);
        }
    }

    public float GetIdleSecondsLeft(ref RandomNumbers randomNumbers)
    {
        return randomNumbers.Range(0, LongestSeconds) * (1 + (LongerIdleAtNight * (1 - Activity)));
    }

    public bool TryGetIdleSeconds(ref RandomNumbers randomNumbers, out float seconds)
    {
        seconds = 0;
        if (randomNumbers.Next() < Activity)
        {
            return false;
        }

        seconds = GetActiveSeconds(ref randomNumbers) * (1 + (LongerIdleAtNight * (1 - Activity)));
        return true;
    }

    public static float GetActiveSeconds(ref RandomNumbers randomNumbers)
    {
        return randomNumbers.Range(ShortestSeconds, LongestSeconds);
    }
}
