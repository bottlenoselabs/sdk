// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Metropolis;

internal record struct Pedestrian(
    int BlockX,
    int BlockZ,
    float Distance,
    float Speed,
    float WalkSecondsLeft,
    RandomNumbers RandomNumbers)
{
    public const float Height = 1.7f;
    public const float LapLength = 4 * SideLength;

    private const float HalfSide = (City.BlockSize / 2) - (City.SidewalkWidth / 2);
    private const float HeightAboveStreet = City.PavementHeight + (Height / 2);
    private const float SideLength = 2 * HalfSide;
    private const int LastSide = 3;
    private const float SlowestSpeed = 1;
    private const float FastestSpeed = 1.8f;

    public static Pedestrian CreateAroundBlock(
        int blockX,
        int blockZ,
        ref RandomNumbers randomNumbers)
    {
        var speed = randomNumbers.Range(SlowestSpeed, FastestSpeed);
        var isClockwise = randomNumbers.Next() < 0.5f;
        return new Pedestrian(
            blockX,
            blockZ,
            Distance: randomNumbers.Range(0, LapLength),
            isClockwise ? speed : -speed,
            WalkSecondsLeft: Daylight.GetActiveSeconds(ref randomNumbers) * randomNumbers.Next(),
            randomNumbers.Split());
    }

    public void Walk(float seconds)
    {
        var distance = (Distance + (Speed * seconds)) % LapLength;
        Distance = distance < 0 ? distance + LapLength : distance;
    }

    public readonly Vector3 GetPosition(in City city)
    {
        var side = Math.Min((int)(Distance / SideLength), LastSide);
        var alongSide = Distance - (side * SideLength) - HalfSide;
        var fromBlockCenter = side switch
        {
            0 => new Vector2(alongSide, -HalfSide),
            1 => new Vector2(HalfSide, alongSide),
            2 => new Vector2(-alongSide, HalfSide),
            _ => new Vector2(-HalfSide, -alongSide)
        };
        return city.GetBlockCenter(BlockX, BlockZ) + new Vector3(fromBlockCenter.X, HeightAboveStreet, fromBlockCenter.Y);
    }
}
