// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;
using static bottlenoselabs.DnaEngine.Tests.WorldTests;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class SystemTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5_000)]
    public void ARunSystemGoesThroughEachMatchingEntityOnce(int count)
    {
        using var test = new WorldTest();
        var world = test.World;
        for (var i = 0; i < count; i++)
        {
            var entity = world.Create(new Position(i, 0), new Velocity(1, 2));
            if (i % 2 == 0)
            {
                world.Add<Frozen>(entity);
            }
        }

        _ = world.Create(new Position(-1, -1));
        world.SetSingleton(new FrameTime(TimeSpan.FromSeconds(0.5)));

        world.Run(new MoveSystem());

        var counter = new JobData<int>(1);
        world.Run(new CountMovedSystem { Count = counter });
        Assert.Equal(count / 2, counter[0]);
        Assert.Empty(test.Problems);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void AScheduledSystemChangesTheSameEntitiesAsARunOne(int workerThreadCount)
    {
        using var run = new WorldTest(workerThreadCount);
        using var scheduled = new WorldTest(workerThreadCount);
        foreach (var world in new[] { run.World, scheduled.World })
        {
            for (var i = 0; i < 3_000; i++)
            {
                _ = world.Create(new Position(i, i), new Velocity(i % 7, 1));
            }

            world.SetSingleton(new FrameTime(TimeSpan.FromSeconds(1)));
        }

        run.World.Run(new MoveSystem());
        var handle = scheduled.World.Schedule(new MoveSystem());
        handle.Wait();

        Assert.Equal(Sum(run.World), Sum(scheduled.World));
        Assert.Empty(run.Problems);
        Assert.Empty(scheduled.Problems);
    }

    [Fact]
    public void SystemsThatWriteTheSameComponentRunInTheOrderTheyWereScheduled()
    {
        using var test = new WorldTest(workerThreadCount: 4);
        var world = test.World;
        var entities = new Entity[2_000];
        for (var i = 0; i < entities.Length; i++)
        {
            entities[i] = world.Create(new Health(i));
        }

        _ = world.Schedule(new AddToHealthSystem { Amount = 3 });
        _ = world.Schedule(new DoubleHealthSystem());
        _ = world.Schedule(new AddToHealthSystem { Amount = -1 });

        for (var i = 0; i < entities.Length; i++)
        {
            Assert.Equal(((i + 3) * 2) - 1, world.Get<Health>(entities[i]).Points);
        }

        Assert.Empty(test.Problems);
    }

    [Fact]
    public void AddedSystemsRunEachFrameInTheirPhase()
    {
        using var test = new WorldTest();
        var world = test.World;
        var entity = world.Create(new Health(1), new Position(0, 0), new Velocity(2, 0));
        world.AddSystem(new DoubleHealthSystem(), SystemPhase.LateUpdate);
        world.AddSystem(new AddToHealthSystem { Amount = 1 });
        world.AddSystem(new MoveSystem());

        for (var frame = 0; frame < 3; frame++)
        {
            world.BeginFrame(TimeSpan.FromSeconds(0.5));
            world.RunSystems();
        }

        Assert.Equal(22, world.Get<Health>(entity).Points);
        Assert.Equal(new Vector2(3, 0), world.Get<Position>(entity).Value);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ChangesFromJobsAreMadeInTheSameOrderEachTime()
    {
        var results = new List<string>();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var test = new WorldTest(workerThreadCount: 4);
            var world = test.World;
            for (var i = 0; i < 3_000; i++)
            {
                _ = world.Create(new Health(i));
            }

            _ = world.Schedule(new SplitSystem());
            world.Sync();

            var description = new List<string>();
            world.Run(new DescribeSystem { Lines = description });
            results.Add(string.Join(";", description));
            Assert.Equal(3_000 - 1_000 + 2_000, world.EntityCount);
            Assert.Empty(test.Problems);
        }

        Assert.Single(results.Distinct());
    }

    [Fact]
    public void ChangesFromARunSystemAreMadeWhenItsDone()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create(new Health(5));

        world.Run(new SpawnChildrenSystem());

        var children = world.GetChildren(parent);
        Assert.Equal(5, children.Count);
        foreach (var child in children)
        {
            Assert.Equal(new Vector2(5, 5), world.Get<Position>(child).Value);
        }

        Assert.Empty(test.Problems);
    }

    [Fact]
    public void SystemsReadComponentsThatDontFragmentAndOtherEntitiesComponents()
    {
        using var test = new WorldTest();
        var world = test.World;
        var target = world.Create(new Position(10, 20));
        var burning = world.Create(new Position(0, 0), new Health(10));
        world.Set(burning, new Burning(4));
        var notBurning = world.Create(new Position(0, 0), new Health(10));
        world.Add<Likes>(burning, target);
        world.Add<Likes>(notBurning, target);

        world.Schedule(new BurnSystem()).Wait();
        world.Schedule(new MoveToLikedSystem { Positions = world.GetReadOnlyComponents<Position>(), Likes = world.GetRelationships<Likes>() }).Wait();

        Assert.Equal(6, world.Get<Health>(burning).Points);
        Assert.Equal(10, world.Get<Health>(notBurning).Points);
        Assert.Equal(new Vector2(10, 20), world.Get<Position>(burning).Value);
        Assert.Equal(new Vector2(10, 20), world.Get<Position>(notBurning).Value);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ASystemWithAnUnsetSingletonFailsAChecks()
    {
        using var test = new WorldTest();
        var world = test.World;
        _ = world.Create(new Position(0, 0), new Velocity(1, 1));

        world.Run(new FallSystem());

        var problem = Assert.Single(test.Problems);
        Assert.Contains("The system FallSystem uses the singleton Gravity, which isn't set", problem, StringComparison.Ordinal);
    }

    private static float Sum(World world)
    {
        var sums = new JobData<float>(1);
        world.Run(new SumPositionsSystem { Sum = sums });
        return sums[0];
    }

    [Without<Frozen>]
    private partial struct MoveSystem : ISystem
    {
        public void Execute(
            ref Position position,
            in Velocity velocity,
            in FrameTime time)
        {
            position.Value += velocity.Value * time.DeltaSeconds;
        }
    }

    [With<Velocity>]
    [Without<Frozen>]
    private partial struct CountMovedSystem : ISystem
    {
        public JobData<int> Count;

        public void Execute(in Position position)
        {
            if (position.Value.Y > 0)
            {
                Count[0]++;
            }
        }
    }

    private partial struct SumPositionsSystem : ISystem
    {
        public JobData<float> Sum;

        public void Execute(in Position position)
        {
            Sum[0] += position.Value.X + position.Value.Y;
        }
    }

    private partial struct AddToHealthSystem : ISystem
    {
        public int Amount;

        public void Execute(ref Health health)
        {
            health.Points += Amount;
        }
    }

    private partial struct DoubleHealthSystem : ISystem
    {
        public void Execute(ref Health health)
        {
            health.Points *= 2;
        }
    }

    private partial struct SplitSystem : ISystem
    {
        public void Execute(
            Entity entity,
            in Health health,
            WorldChanges changes)
        {
            if (health.Points % 3 != 0)
            {
                return;
            }

            changes.Destroy(entity);
            for (var i = 0; i < 2; i++)
            {
                var piece = changes.Create();
                changes.Set(piece, new Health((health.Points * 10) + i));
            }
        }
    }

    private partial struct DescribeSystem : ISystem
    {
        public List<string> Lines;

        public void Execute(Entity entity, in Health health)
        {
            Lines.Add(string.Create(CultureInfo.InvariantCulture, $"{entity.Index}:{health.Points}"));
        }
    }

    private partial struct SpawnChildrenSystem : ISystem
    {
        public void Execute(
            Entity entity,
            in Health health,
            WorldChanges changes)
        {
            for (var i = 0; i < health.Points; i++)
            {
                var child = changes.Create();
                changes.Set(child, new Position(health.Points, health.Points));
                changes.SetParent(child, entity);
            }
        }
    }

    private partial struct BurnSystem : ISystem
    {
        public void Execute(ref Health health, in Burning burning)
        {
            health.Points -= (int)burning.Seconds;
        }
    }

    [With<Health>]
    private partial struct MoveToLikedSystem : ISystem
    {
        public ReadOnlyComponents<Position> Positions;
        public ReadOnlyRelationships<Likes> Likes;

        public void Execute(Entity entity, ref Position position)
        {
            foreach (var target in Likes.GetTargets(entity))
            {
                position.Value = Positions.Get(target).Value;
            }
        }
    }

    private partial struct FallSystem : ISystem
    {
        public void Execute(ref Velocity velocity, in Gravity gravity)
        {
            velocity.Value += new Vector2(0, gravity.Acceleration);
        }
    }
}
