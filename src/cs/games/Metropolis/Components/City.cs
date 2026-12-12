// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Metropolis;

[Singleton]
internal readonly record struct City(int BlocksPerSide)
{
    public const float BlockSize = 64;
    public const float StreetWidth = 16;
    public const float Pitch = BlockSize + StreetWidth;
    public const float LaneOffset = 1.75f;
    public const float CurbOffset = 6.75f;
    public const float SidewalkWidth = 3;
    public const float PavementHeight = 0.3f;
    public const float SightDistance = 6000;

    public float Size => BlocksPerSide * Pitch;

    public float GetStreet(int index)
    {
        return (index * Pitch) - (Size / 2);
    }

    public bool HasCrossing(int streetX, int streetZ)
    {
        return streetX >= 0 && streetX <= BlocksPerSide && streetZ >= 0 && streetZ <= BlocksPerSide;
    }

    public Vector3 GetBlockCenter(int blockX, int blockZ)
    {
        return new Vector3(GetStreet(blockX) + (Pitch / 2), 0, GetStreet(blockZ) + (Pitch / 2));
    }
}
