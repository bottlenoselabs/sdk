// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.DnaEngine.Tests.WorldTests;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class SystemMeasurementTests
{
    private const int EntityCount = 4_000;

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void ASystemsTimeAndChunksAreThoseOfTheLastFrame(int workerThreadCount)
    {
        using var test = CreateTest(workerThreadCount);
        var world = test.World;
        world.IsMeasuringSystems = true;
        world.AddSystem(new OrbitSystem());

        RunFrame(world);
        var once = Find(world, nameof(OrbitSystem));
        world.Schedule(new OrbitSystem()).Wait();
        RunFrame(world);
        var twice = Find(world, nameof(OrbitSystem));

        Assert.True(once.ChunkCount > 1, $"{once.ChunkCount} chunks");
        Assert.True(once.ExecuteTime > TimeSpan.Zero, $"{once.ExecuteTime}");
        Assert.Equal(TimeSpan.Zero, once.ApplyTime);
        Assert.Equal(2 * once.ChunkCount, twice.ChunkCount);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ASystemThatDidntRunInTheLastFrameHasNoTime()
    {
        using var test = CreateTest();
        var world = test.World;
        world.IsMeasuringSystems = true;
        world.Schedule(new OrbitSystem()).Wait();
        world.BeginFrame(TimeSpan.Zero);

        world.BeginFrame(TimeSpan.Zero);

        Assert.Equal(new SystemMeasurement(nameof(OrbitSystem), TimeSpan.Zero, TimeSpan.Zero, 0), Find(world, nameof(OrbitSystem)));
    }

    [Fact]
    public void NothingIsMeasuredUntilTheWorldIsAsked()
    {
        using var test = CreateTest();
        var world = test.World;
        world.AddSystem(new OrbitSystem());

        RunFrame(world);

        Assert.Equal(new SystemMeasurement(nameof(OrbitSystem), TimeSpan.Zero, TimeSpan.Zero, 0), Find(world, nameof(OrbitSystem)));
    }

    [Fact]
    public void ASystemThatTheMainThreadRunsIsMeasuredToo()
    {
        using var test = CreateTest();
        var world = test.World;
        world.IsMeasuringSystems = true;
        world.Schedule(new OrbitSystem()).Wait();
        world.BeginFrame(TimeSpan.Zero);
        var scheduled = Find(world, nameof(OrbitSystem));

        world.Run(new OrbitSystem());
        world.BeginFrame(TimeSpan.Zero);
        var run = Find(world, nameof(OrbitSystem));

        Assert.Equal(scheduled.ChunkCount, run.ChunkCount);
        Assert.True(run.ExecuteTime > TimeSpan.Zero, $"{run.ExecuteTime}");
    }

    [Fact]
    public void ApplyingASystemsChangesIsMeasuredApart()
    {
        using var test = CreateTest();
        var world = test.World;
        world.IsMeasuringSystems = true;
        world.AddSystem(new FreezeSystem());

        RunFrame(world);
        var scheduled = Find(world, nameof(FreezeSystem));
        world.Run(new ThawSystem());
        world.BeginFrame(TimeSpan.Zero);
        var run = Find(world, nameof(ThawSystem));

        Assert.True(scheduled.ApplyTime > TimeSpan.Zero, $"{scheduled.ApplyTime}");
        Assert.True(run.ApplyTime > TimeSpan.Zero, $"{run.ApplyTime}");
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void TheWorldsTransformSystemsAreNamedAfterTheirTransform()
    {
        using var test = new WorldTest();
        var world = test.World;
        world.IsMeasuringSystems = true;
        _ = world.Create(new Transform3D());
        _ = world.Create(new Transform2D());

        RunFrame(world);

        Assert.Equal(1, Find(world, "TransformSystem<Transform3D>").ChunkCount);
        Assert.Equal(1, Find(world, "TransformSystem<Transform2D>").ChunkCount);
    }

    private static WorldTest CreateTest(int workerThreadCount = 2)
    {
        var test = new WorldTest(workerThreadCount);
        for (var i = 0; i < EntityCount; i++)
        {
            _ = test.World.Create(new Position(i, 0), new Velocity(1, 0));
        }

        return test;
    }

    private static void RunFrame(World world)
    {
        world.RunSystems();
        world.BeginFrame(TimeSpan.FromSeconds(1 / 60.0));
    }

    private static SystemMeasurement Find(World world, string name)
    {
        for (var i = 0; i < world.SystemCount; i++)
        {
            var measurement = world.GetSystemMeasurement(i);
            if (measurement.Name == name)
            {
                return measurement;
            }
        }

        Assert.Fail($"The world has no system named {name}.");
        return default;
    }

    private partial struct OrbitSystem : ISystem
    {
        public void Execute(ref Position position, in Velocity velocity)
        {
            for (var step = 0; step < 16; step++)
            {
                var turned = Vector2.Transform(position.Value, Matrix3x2.CreateRotation(velocity.Value.X / 100));
                position.Value = turned + velocity.Value;
            }
        }
    }

    [Without<Frozen>]
    private partial struct FreezeSystem : ISystem
    {
        public void Execute(
            Entity entity,
            in Position position,
            WorldChanges changes)
        {
            _ = position;
            changes.Set(entity, default(Frozen));
        }
    }

    [With<Frozen>]
    private partial struct ThawSystem : ISystem
    {
        public void Execute(
            Entity entity,
            in Position position,
            WorldChanges changes)
        {
            _ = position;
            changes.Remove<Frozen>(entity);
        }
    }
}
