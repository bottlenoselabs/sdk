// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using static bottlenoselabs.DnaEngine.Tests.WorldTests;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class ChangeDetectionTests
{
    private const int StillCount = 4_000;
    private const int MoverCount = 10;

    [Fact]
    public void ASystemThatAsksForChangesGoesThroughEverythingTheFirstTime()
    {
        using var test = new ChangeTest();

        test.World.Run(new SeeChangesSystem());

        Assert.Equal(StillCount, test.Count(test.Still, timesSeen: 1));
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 1));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ItGoesThroughNothingWhenNothingWasWritten()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        world.Run(new SeeChangesSystem());
        world.Schedule(new SeeChangesSystem()).Wait();
        world.Run(new SeeChangesSystem());

        Assert.Equal(StillCount, test.Count(test.Still, timesSeen: 1));
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 1));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ItGoesThroughTheChunkOfAnEntityThatWorldSetWrote()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        world.Set(test.Still[1_500], new Position(-3, 0));
        world.Run(new SeeChangesSystem());

        Assert.Equal(-3, world.Get<Seen>(test.Still[1_500]).LastX);
        AssertOnlyOneChunkWasSeenAgain(test, writtenIndex: 1_500);
    }

    [Fact]
    public void ItGoesThroughTheChunkOfAnEntityThatWorldGetRefGaveToWrite()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        world.GetRef<Position>(test.Still[3_999]) = new Position(-3, 0);
        world.Run(new SeeChangesSystem());

        Assert.Equal(-3, world.Get<Seen>(test.Still[3_999]).LastX);
        AssertOnlyOneChunkWasSeenAgain(test, writtenIndex: 3_999);
    }

    [Fact]
    public void ItGoesThroughTheChunkOfAnEntityThatComponentsGaveToWriteOnTheMainThread()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        world.GetComponents<Position>().Get(test.Still[0]) = new Position(-3, 0);
        world.Run(new SeeChangesSystem());

        Assert.Equal(-3, world.Get<Seen>(test.Still[0]).LastX);
        AssertOnlyOneChunkWasSeenAgain(test, writtenIndex: 0);
    }

    [Fact]
    public void ItGoesThroughTheChunkOfAnEntityThatTheInspectorGaveToWrite()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        Unsafe.As<byte, Position>(ref world.GetComponentData(test.Still[2_000], ComponentType.Of<Position>())) = new Position(-3, 0);
        world.Run(new SeeChangesSystem());

        Assert.Equal(-3, world.Get<Seen>(test.Still[2_000]).LastX);
        AssertOnlyOneChunkWasSeenAgain(test, writtenIndex: 2_000);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItGoesThroughTheChunkOfAnEntityThatASystemSetLater(bool isScheduled)
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        RunOrSchedule(world, new SetPositionSystem { Target = test.Still[1_500] }, isScheduled);
        world.Sync();
        world.Run(new SeeChangesSystem());

        Assert.Equal(-3, world.Get<Seen>(test.Still[1_500]).LastX);
        AssertOnlyOneChunkWasSeenAgain(test, writtenIndex: 1_500);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItGoesThroughWhatASystemTookToWriteEvenWhenTheSystemWroteNothing(bool isScheduled)
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        if (isScheduled)
        {
            world.Schedule(new TouchSystem()).Wait();
        }
        else
        {
            world.Run(new TouchSystem());
        }

        world.Run(new SeeChangesSystem());

        Assert.Equal(StillCount, test.Count(test.Still, timesSeen: 1));
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 2));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ItGoesThroughEverythingAfterAJobThatCanWriteAnyEntity()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        _ = test.Jobs.Schedule(new NudgeJob { Positions = world.GetComponents<Position>(), Entity = test.Still[1_500] });
        world.Run(new SeeChangesSystem());

        Assert.Equal(1_501, world.Get<Seen>(test.Still[1_500]).LastX);
        Assert.Equal(StillCount, test.Count(test.Still, timesSeen: 2));
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 2));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ItGoesThroughEverythingAfterAScheduledSystemThatCanWriteAnyEntity()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        world.Schedule(new NudgeSystem { Positions = world.GetComponents<Position>(), Target = test.Still[1_500] }).Wait();
        world.Run(new SeeChangesSystem());

        Assert.Equal(1_500 + MoverCount, world.Get<Seen>(test.Still[1_500]).LastX);
        Assert.Equal(StillCount, test.Count(test.Still, timesSeen: 2));
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 2));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ItGoesThroughTheChunkThatAnEntityArrivesIn()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        var created = world.Create(new Position(-3, 0), default(Seen));
        world.Add<Frozen>(test.Still[1_500]);
        world.Run(new SeeChangesSystem());

        Assert.Equal(new Seen(1, -3), world.Get<Seen>(created));
        Assert.Equal(2, world.Get<Seen>(test.Still[1_500]).Times);
        Assert.Equal(2, world.Get<Seen>(test.Still[StillCount - 1]).Times);
        Assert.Equal(1, world.Get<Seen>(test.Still[0]).Times);
        Assert.InRange(test.Count(test.Still, timesSeen: 2), 2, StillCount / 2);
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 1));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ItGoesThroughTheChunkThatAnEntityMovesInToFillAGap()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        world.Destroy(test.Still[0]);
        world.Run(new SeeChangesSystem());

        Assert.Equal(2, world.Get<Seen>(test.Still[StillCount - 1]).Times);
        Assert.Equal(2, world.Get<Seen>(test.Still[1]).Times);
        Assert.Equal(1, world.Get<Seen>(test.Still[StillCount - 2]).Times);
        Assert.InRange(test.Count(test.Still, timesSeen: 2), 2, StillCount / 4);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ItGoesThroughAnEntityOfAKindThatIsNew()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        var created = world.Create(new Position(-3, 0), default(Seen), new Health(1));
        world.Run(new SeeChangesSystem());

        Assert.Equal(new Seen(1, -3), world.Get<Seen>(created));
        Assert.Equal(StillCount, test.Count(test.Still, timesSeen: 1));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ReadingIsntWriting()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeChangesSystem());

        Assert.True(world.TryGet<Position>(test.Still[1_500], out var position));
        Assert.Equal(position, world.Get<Position>(test.Still[1_500]));
        Assert.True(world.Has<Position>(test.Still[1_500]));
        Assert.Equal(position, world.GetReadOnlyComponents<Position>().Get(test.Still[1_500]));
        Assert.True(world.GetComponents<Position>().Has(test.Still[1_500]));
        world.Run(new ReadSystem { Positions = world.GetReadOnlyComponents<Position>() });
        world.Schedule(new ReadSystem { Positions = world.GetReadOnlyComponents<Position>() }).Wait();
        world.Set(test.Still[1_500], new Seen(1, 1_500));
        world.Set(test.Movers[0], new Velocity(4, 4));
        world.Run(new SeeChangesSystem());

        Assert.Equal(StillCount, test.Count(test.Still, timesSeen: 1));
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 1));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ASystemThatAsksForTheChangesOfTwoComponentsGoesThroughTheChangesOfEither()
    {
        using var test = new ChangeTest();
        var world = test.World;
        world.Run(new SeeEitherChangeSystem());
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 1));

        world.Set(test.Movers[0], new Velocity(4, 4));
        world.Run(new SeeEitherChangeSystem());
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 2));

        world.Set(test.Movers[0], new Position(4, 4));
        world.Run(new SeeEitherChangeSystem());
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 3));

        world.Run(new SeeEitherChangeSystem());
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 3));
        Assert.Equal(StillCount, test.Count(test.Still, timesSeen: 0));
        Assert.Empty(test.Problems);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatASystemWritesItselfDoesntMakeItRunAgain(bool isScheduled)
    {
        using var test = new ChangeTest();
        var world = test.World;
        var entity = test.Movers[3];
        world.Set(entity, new Position(0, 0));

        for (var i = 0; i < 3; i++)
        {
            RunOrSchedule(world, new MoveChangedSystem(), isScheduled);
        }

        Assert.Equal(1, world.Get<Position>(entity).Value.X);

        world.Set(entity, new Position(10, 0));
        RunOrSchedule(world, new MoveChangedSystem(), isScheduled);
        RunOrSchedule(world, new MoveChangedSystem(), isScheduled);

        Assert.True(world.TryGet<Position>(entity, out var position));
        Assert.Equal(11, position.Value.X);
        Assert.Empty(test.Problems);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatASystemThatAsksForChangesWritesIsAChangeForAnotherSystem(bool isScheduled)
    {
        using var test = new ChangeTest();
        var world = test.World;
        RunOrSchedule(world, new SeeChangesSystem(), isScheduled);
        world.Run(new CountSeenSystem());
        Assert.Equal(new Velocity(2, 0), world.Get<Velocity>(test.Movers[3]));

        RunOrSchedule(world, new SeeChangesSystem(), isScheduled);
        world.Run(new CountSeenSystem());
        Assert.True(world.TryGet<Velocity>(test.Movers[3], out var velocity));
        Assert.Equal(new Velocity(2, 0), velocity);

        world.Set(test.Movers[0], new Position(4, 4));
        RunOrSchedule(world, new SeeChangesSystem(), isScheduled);
        world.Run(new CountSeenSystem());

        Assert.True(world.TryGet(test.Movers[3], out velocity));
        Assert.Equal(new Velocity(3, 0), velocity);
        Assert.Empty(test.Problems);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void AWriteByASystemThatRanBeforeIsSeenInTheSameFrame(int workerThreadCount)
    {
        using var test = new ChangeTest(workerThreadCount);
        var world = test.World;
        world.AddSystem(new MoveRightSystem());
        world.AddSystem(new SeeChangesSystem());

        for (var frame = 1; frame <= 3; frame++)
        {
            world.RunSystems();

            Assert.Equal(MoverCount, test.Count(test.Movers, new Seen(frame, frame)));
            Assert.Equal(StillCount, test.Count(test.Still, timesSeen: 1));
        }

        Assert.Empty(test.Problems);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void AWriteByASystemThatRanAfterIsSeenInTheNextFrame(int workerThreadCount)
    {
        using var test = new ChangeTest(workerThreadCount);
        var world = test.World;
        world.AddSystem(new SeeChangesSystem());
        world.AddSystem(new MoveRightSystem());

        for (var frame = 1; frame <= 3; frame++)
        {
            world.RunSystems();

            Assert.Equal(MoverCount, test.Count(test.Movers, new Seen(frame, frame - 1)));
            Assert.Equal(StillCount, test.Count(test.Still, timesSeen: 1));
        }

        Assert.Empty(test.Problems);
    }

    [Fact]
    public void AQueryDoesntFollowTheChangesOfComponentsThatArentInTables()
    {
        var query = new SystemQuery("BurnSystem");
        var builder = new SystemQueryBuilder(query);

        builder.Changed<Burning>();
        builder.Changed<Gravity>();
        builder.Changed<Likes>();
        Assert.Empty(query.Terms);
        Assert.False(query.HasChangedTerms);

        builder.Changed<Position>();
        Assert.Equal(new SystemTerm(ComponentType.Of<Position>(), SystemTermKind.Changed), Assert.Single(query.Terms));
        Assert.True(query.HasChangedTerms);
    }

    private static void RunOrSchedule<TSystem>(
        World world,
        in TSystem system,
        bool isScheduled)
        where TSystem : struct, ISystem
    {
        if (isScheduled)
        {
            world.Schedule(system).Wait();
        }
        else
        {
            world.Run(system);
        }
    }

    private static void AssertOnlyOneChunkWasSeenAgain(ChangeTest test, int writtenIndex)
    {
        var first = Array.FindIndex(test.Still, x => test.GetSeen(x).Times == 2);
        var last = Array.FindLastIndex(test.Still, x => test.GetSeen(x).Times == 2);
        var count = test.Count(test.Still, timesSeen: 2);
        Assert.InRange(writtenIndex, first, last);
        Assert.Equal(last - first + 1, count);
        Assert.InRange(count, 1, StillCount / 4);
        Assert.Equal(StillCount - count, test.Count(test.Still, timesSeen: 1));
        Assert.Equal(MoverCount, test.Count(test.Movers, timesSeen: 1));
        Assert.Empty(test.Problems);
    }

    internal record struct Seen(int Times, float LastX);

    [Changed<Position>]
    private partial struct SeeChangesSystem : ISystem
    {
        public void Execute(in Position position, ref Seen seen)
        {
            seen.Times++;
            seen.LastX = position.Value.X;
        }
    }

    [Changed<Position>]
    [Changed<Velocity>]
    private partial struct SeeEitherChangeSystem : ISystem
    {
        public void Execute(ref Seen seen)
        {
            seen.Times++;
        }
    }

    [Changed<Position>]
    [With<Velocity>]
    private partial struct MoveChangedSystem : ISystem
    {
        public void Execute(ref Position position)
        {
            position.Value += Vector2.UnitX;
        }
    }

    [With<Velocity>]
    private partial struct MoveRightSystem : ISystem
    {
        public void Execute(ref Position position)
        {
            position.Value += Vector2.UnitX;
        }
    }

    [Changed<Seen>]
    private partial struct CountSeenSystem : ISystem
    {
        public void Execute(ref Velocity velocity)
        {
            velocity.Value += Vector2.UnitX;
        }
    }

    [With<Velocity>]
    private partial struct TouchSystem : ISystem
    {
        public void Execute(ref Position position)
        {
            _ = position;
        }
    }

    private partial struct ReadSystem : ISystem
    {
        public ReadOnlyComponents<Position> Positions;

        public void Execute(
            Entity entity,
            in Position position,
            ref Velocity velocity)
        {
            velocity.Value = position.Value + Positions.Get(entity).Value;
        }
    }

    [With<Velocity>]
    private partial struct SetPositionSystem : ISystem
    {
        public Entity Target;

        public void Execute(in Seen seen, WorldChanges changes)
        {
            changes.Set(Target, new Position(-3 * seen.Times, 0));
        }
    }

    private partial struct NudgeSystem : ISystem
    {
        public Components<Position> Positions;
        public Entity Target;

        public void Execute(in Velocity velocity)
        {
            Positions.Get(Target).Value += velocity.Value;
        }
    }

    private partial struct NudgeJob : IJob
    {
        public Components<Position> Positions;
        public Entity Entity;

        public void Execute()
        {
            Positions.Get(Entity).Value += Vector2.UnitX;
        }
    }

    private sealed class ChangeTest : IDisposable
    {
        private readonly WorldTest _test;

        public ChangeTest(int workerThreadCount = 2)
        {
            _test = new WorldTest(workerThreadCount);
            Still = new Entity[StillCount];
            for (var i = 0; i < Still.Length; i++)
            {
                Still[i] = World.Create(new Position(i, 0), default(Seen));
            }

            Movers = new Entity[MoverCount];
            for (var i = 0; i < Movers.Length; i++)
            {
                Movers[i] = World.Create(new Position(0, 0), default(Seen), new Velocity(1, 0));
            }
        }

        public World World => _test.World;

        public Jobs Jobs => _test.Jobs;

        public Entity[] Still { get; }

        public Entity[] Movers { get; }

        public IReadOnlyCollection<string> Problems => _test.Problems;

        public Seen GetSeen(Entity entity)
        {
            return World.TryGet<Seen>(entity, out var seen) ? seen : new Seen(-1, 0);
        }

        public int Count(Entity[] entities, int timesSeen)
        {
            var count = 0;
            foreach (var entity in entities)
            {
                if (GetSeen(entity).Times == timesSeen)
                {
                    count++;
                }
            }

            return count;
        }

        public int Count(Entity[] entities, Seen seen)
        {
            var count = 0;
            foreach (var entity in entities)
            {
                if (GetSeen(entity) == seen)
                {
                    count++;
                }
            }

            return count;
        }

        public void Dispose()
        {
            _test.Dispose();
        }
    }
}
