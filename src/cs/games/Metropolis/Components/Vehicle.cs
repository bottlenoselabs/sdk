// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace Metropolis;

internal record struct Vehicle(
    int CrossingX,
    int CrossingZ,
    int Heading,
    float Distance,
    float Side,
    float Speed,
    float TripSecondsLeft,
    RandomNumbers RandomNumbers)
{
    public const float HeightAboveStreet = 0.85f;

    private const float SlowestSpeed = 8;
    private const float FastestSpeed = 14;
    private const int HeadingCount = 4;
    private const int Straight = 0;
    private const int Right = 1;
    private const int Back = 2;
    private const int Left = 3;

    private static readonly int[] StepsX = [1, 0, -1, 0];
    private static readonly int[] StepsZ = [0, 1, 0, -1];
    private static readonly int[] TurnsStraightFirst = [Straight, Right, Left, Back];
    private static readonly int[] TurnsRightFirst = [Right, Straight, Left, Back];
    private static readonly int[] TurnsLeftFirst = [Left, Straight, Right, Back];

    public static Vehicle CreateNextToBlock(
        int blockX,
        int blockZ,
        ref RandomNumbers randomNumbers)
    {
        var heading = randomNumbers.Index(HeadingCount);
        var farSide = randomNumbers.Index(2);
        var isAlongX = StepsX[heading] != 0;
        var isTowardLess = StepsX[heading] + StepsZ[heading] < 0;
        var start = isTowardLess ? 1 : 0;
        return new Vehicle(
            CrossingX: blockX + (isAlongX ? start : farSide),
            CrossingZ: blockZ + (isAlongX ? farSide : start),
            heading,
            Distance: randomNumbers.Range(0, City.Pitch),
            City.LaneOffset,
            Speed: randomNumbers.Range(SlowestSpeed, FastestSpeed),
            TripSecondsLeft: Daylight.GetActiveSeconds(ref randomNumbers) * randomNumbers.Next(),
            randomNumbers.Split());
    }

    public void PassCrossing(in City city)
    {
        CrossingX += StepsX[Heading];
        CrossingZ += StepsZ[Heading];

        var randomNumbers = RandomNumbers;
        var choice = randomNumbers.Next();
        RandomNumbers = randomNumbers;

        var turns = TurnsStraightFirst;
        if (choice > 0.75f)
        {
            turns = TurnsLeftFirst;
        }
        else if (choice > 0.5f)
        {
            turns = TurnsRightFirst;
        }

        foreach (var turn in turns)
        {
            var heading = (Heading + turn) % HeadingCount;
            if (city.HasCrossing(CrossingX + StepsX[heading], CrossingZ + StepsZ[heading]))
            {
                Heading = heading;
                return;
            }
        }
    }

    public readonly Matrix4x4 GetPlacement(in City city)
    {
        var forward = new Vector3(StepsX[Heading], 0, StepsZ[Heading]);
        var right = new Vector3(-forward.Z, 0, forward.X);
        var crossing = new Vector3(city.GetStreet(CrossingX), HeightAboveStreet, city.GetStreet(CrossingZ));
        var position = crossing + (forward * Distance) + (right * Side);
        return new Matrix4x4(
            right.X, 0, right.Z, 0,
            0, 1, 0, 0,
            -forward.X, 0, -forward.Z, 0,
            position.X, position.Y, position.Z, 1);
    }
}
