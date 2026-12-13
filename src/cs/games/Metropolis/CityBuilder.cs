// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Metropolis;

internal static class CityBuilder
{
    private const int LotsPerSide = 3;
    private const float LotSize = (City.BlockSize - (2 * City.SidewalkWidth)) / LotsPerSide;
    private const int ParkLot = 4;
    private const int TreesPerBlock = 10;
    private const int VehiclesPerBlock = 4;
    private const int PedestriansPerBlock = 8;

    private const float LawnHeight = 0.1f;
    private const float LowRiseHeight = 30;
    private const float TowersTimesTaller = 5;
    private const float DowntownShare = 0.5f;
    private const float WheelRadius = 0.35f;

    private const float AlwaysDrawn = float.MaxValue;
    private const float LawnDrawDistance = 2500;
    private const float TreeDrawDistance = 700;
    private const float VehicleDrawDistance = 1200;
    private const float WheelDrawDistance = 120;
    private const float PedestrianDrawDistance = 300;

    private static readonly Vector3 StreetColor = new(0.17f, 0.17f, 0.19f);
    private static readonly Vector3 PavementColor = new(0.52f, 0.52f, 0.5f);
    private static readonly Vector3 LawnColor = new(0.3f, 0.47f, 0.24f);
    private static readonly Vector3 TreeColor = new(0.18f, 0.4f, 0.16f);
    private static readonly Vector3 WheelColor = new(0.06f, 0.06f, 0.06f);
    private static readonly Vector3 VehicleSize = new(1.9f, 1.3f, 4.4f);
    private static readonly Vector3 WheelSize = new(0.25f, 2 * WheelRadius, 2 * WheelRadius);
    private static readonly Vector3 PedestrianSize = new(0.5f, Pedestrian.Height, 0.35f);

    private static readonly Vector3[] BuildingColors =
    [
        new(0.62f, 0.6f, 0.56f),
        new(0.48f, 0.52f, 0.58f),
        new(0.7f, 0.62f, 0.5f),
        new(0.55f, 0.38f, 0.32f),
        new(0.8f, 0.78f, 0.74f),
        new(0.35f, 0.4f, 0.45f)
    ];

    private static readonly Vector3[] VehicleColors =
    [
        new(0.9f, 0.9f, 0.9f),
        new(0.1f, 0.1f, 0.12f),
        new(0.6f, 0.62f, 0.65f),
        new(0.75f, 0.12f, 0.1f),
        new(0.15f, 0.3f, 0.65f),
        new(0.95f, 0.75f, 0.1f)
    ];

    private static readonly Vector3[] ClothesColors =
    [
        new(0.85f, 0.3f, 0.25f),
        new(0.2f, 0.45f, 0.75f),
        new(0.9f, 0.85f, 0.7f),
        new(0.25f, 0.25f, 0.3f),
        new(0.3f, 0.6f, 0.4f)
    ];

    private static readonly Vector3[] WheelOffsets =
    [
        new(-0.95f, WheelRadius - Vehicle.HeightAboveStreet, -1.4f),
        new(0.95f, WheelRadius - Vehicle.HeightAboveStreet, -1.4f),
        new(-0.95f, WheelRadius - Vehicle.HeightAboveStreet, 1.4f),
        new(0.95f, WheelRadius - Vehicle.HeightAboveStreet, 1.4f)
    ];

    public static CityCounts Build(
        World world,
        in City city,
        in Daylight daylight)
    {
        var groundSize = city.Size + (4 * City.StreetWidth);
        _ = world.Create(
            new Transform3D(Matrix4x4.CreateTranslation(0, -0.5f, 0)),
            new Box(new Vector3(groundSize, 1, groundSize), StreetColor, AlwaysDrawn),
            new StringName("Ground"u8));

        for (var blockZ = 0; blockZ < city.BlocksPerSide; blockZ++)
        {
            for (var blockX = 0; blockX < city.BlocksPerSide; blockX++)
            {
                var randomNumbers = RandomNumbers.FromSeed((uint)((blockZ * city.BlocksPerSide) + blockX + 1));
                var blockCenter = city.GetBlockCenter(blockX, blockZ);
                AddLots(world, city, blockCenter, ref randomNumbers);
                for (var i = 0; i < VehiclesPerBlock; i++)
                {
                    AddVehicle(world, city, daylight, Vehicle.CreateNextToBlock(blockX, blockZ, ref randomNumbers));
                }

                for (var i = 0; i < PedestriansPerBlock; i++)
                {
                    AddPedestrian(world, city, daylight, Pedestrian.CreateAroundBlock(blockX, blockZ, ref randomNumbers));
                }
            }
        }

        var blockCount = city.BlocksPerSide * city.BlocksPerSide;
        var vehicleCount = blockCount * VehiclesPerBlock;
        var pedestrianCount = blockCount * PedestriansPerBlock;
        var stillCount = 1 + (blockCount * ((LotsPerSide * LotsPerSide) + 1 + TreesPerBlock));
        var boxCount = stillCount + (vehicleCount * (1 + WheelOffsets.Length)) + pedestrianCount;
        return new CityCounts(boxCount, vehicleCount, pedestrianCount);
    }

    private static void AddLots(
        World world,
        in City city,
        Vector3 blockCenter,
        ref RandomNumbers randomNumbers)
    {
        var pavementCenter = blockCenter + new Vector3(0, City.PavementHeight / 2, 0);
        _ = world.Create(
            new Transform3D(Matrix4x4.CreateTranslation(pavementCenter)),
            new Box(new Vector3(City.BlockSize, City.PavementHeight, City.BlockSize), PavementColor, City.SightDistance));

        var fromCityCenter = new Vector2(blockCenter.X, blockCenter.Z).Length();
        var downtownRadius = city.Size * DowntownShare / 2;
        var downtown = MathF.Max(0, 1 - (fromCityCenter / downtownRadius));
        var tallest = LowRiseHeight * (1 + (TowersTimesTaller * downtown * downtown));

        for (var lot = 0; lot < LotsPerSide * LotsPerSide; lot++)
        {
            var lotColumn = (lot % LotsPerSide) - 1;
            var lotRow = (lot / LotsPerSide) - 1;
            var lotCenter = blockCenter + new Vector3(lotColumn * LotSize, City.PavementHeight, lotRow * LotSize);
            if (lot == ParkLot)
            {
                AddPark(world, lotCenter, ref randomNumbers);
                continue;
            }

            var width = randomNumbers.Range(0.55f, 0.9f) * LotSize;
            var height = randomNumbers.Range(0.3f, 1) * tallest;
            var depth = randomNumbers.Range(0.55f, 0.9f) * LotSize;
            var color = BuildingColors[randomNumbers.Index(BuildingColors.Length)] * randomNumbers.Range(0.85f, 1.1f);
            var center = lotCenter + new Vector3(0, height / 2, 0);
            _ = world.Create(
                new Transform3D(Matrix4x4.CreateTranslation(center)),
                new Box(new Vector3(width, height, depth), color, City.SightDistance));
        }
    }

    private static void AddPark(
        World world,
        Vector3 lotCenter,
        ref RandomNumbers randomNumbers)
    {
        var lawnCenter = lotCenter + new Vector3(0, LawnHeight / 2, 0);
        _ = world.Create(
            new Transform3D(Matrix4x4.CreateTranslation(lawnCenter)),
            new Box(new Vector3(LotSize, LawnHeight, LotSize), LawnColor, LawnDrawDistance));

        var farthestFromCenter = (LotSize / 2) - 2;
        for (var i = 0; i < TreesPerBlock; i++)
        {
            var width = randomNumbers.Range(2.5f, 4);
            var height = randomNumbers.Range(5, 10);
            var fromLotCenter = new Vector3(
                randomNumbers.Range(-farthestFromCenter, farthestFromCenter),
                LawnHeight + (height / 2),
                randomNumbers.Range(-farthestFromCenter, farthestFromCenter));
            var color = TreeColor * randomNumbers.Range(0.8f, 1.3f);
            _ = world.Create(
                new Transform3D(Matrix4x4.CreateTranslation(lotCenter + fromLotCenter)),
                new Box(new Vector3(width, height, width), color, TreeDrawDistance));
        }
    }

    private static void AddVehicle(
        World world,
        in City city,
        in Daylight daylight,
        Vehicle vehicle)
    {
        var randomNumbers = vehicle.RandomNumbers;
        var color = VehicleColors[randomNumbers.Index(VehicleColors.Length)];
        var isIdle = randomNumbers.Next() > daylight.ActiveShare;
        var idle = new Idle(daylight.GetIdleSecondsLeft(ref randomNumbers));
        vehicle.RandomNumbers = randomNumbers;
        if (isIdle)
        {
            vehicle.Side = City.CurbOffset;
            vehicle.Distance = Math.Clamp(vehicle.Distance, DriveSystem.ClosestToCrossing, City.Pitch - DriveSystem.ClosestToCrossing);
        }

        var box = new Box(VehicleSize, color, VehicleDrawDistance);
        var transform = new Transform3D(vehicle.GetPlacement(city));
        var entity = isIdle ? world.Create(transform, box, vehicle, idle) : world.Create(transform, box, vehicle);

        var wheelBox = new Box(WheelSize, WheelColor, WheelDrawDistance);
        foreach (var offset in WheelOffsets)
        {
            var wheel = new Wheel(offset, WheelRadius, Angle: 0);
            var wheelTransform = new Transform3D(Matrix4x4.CreateTranslation(offset));
            var wheelEntity = isIdle ? world.Create(wheelTransform, wheelBox, wheel, idle) : world.Create(wheelTransform, wheelBox, wheel);
            world.SetParent(wheelEntity, entity);
        }
    }

    private static void AddPedestrian(
        World world,
        in City city,
        in Daylight daylight,
        Pedestrian pedestrian)
    {
        var randomNumbers = pedestrian.RandomNumbers;
        var color = ClothesColors[randomNumbers.Index(ClothesColors.Length)];
        var isIdle = randomNumbers.Next() > daylight.ActiveShare;
        var idle = new Idle(daylight.GetIdleSecondsLeft(ref randomNumbers));
        pedestrian.RandomNumbers = randomNumbers;

        var box = new Box(PedestrianSize, color, PedestrianDrawDistance);
        var transform = new Transform3D(Matrix4x4.CreateTranslation(pedestrian.GetPosition(city)));
        _ = isIdle ? world.Create(transform, box, pedestrian, idle) : world.Create(transform, box, pedestrian);
    }
}
