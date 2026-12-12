// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Metropolis;

internal record struct RandomNumbers(uint State)
{
    public static RandomNumbers FromSeed(uint seed)
    {
        return new RandomNumbers((seed * 0x9E3779B9u) | 1u);
    }

    public float Next()
    {
        var state = State;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        State = state;
        return (state >> 8) * (1f / (1 << 24));
    }

    public float Range(float minimum, float maximum)
    {
        return minimum + (Next() * (maximum - minimum));
    }

    public int Index(int count)
    {
        return Math.Min((int)(Next() * count), count - 1);
    }

    public RandomNumbers Split()
    {
        _ = Next();
        return FromSeed(State);
    }
}
