// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using System.Numerics;
using Microsoft.Extensions.Logging;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class WorldTests
{
    [Fact]
    public void ACreatedEntityIsAliveUntilItsDestroyed()
    {
        using var test = new WorldTest();
        var world = test.World;

        var first = world.Create();
        var second = world.Create(new Position(1, 2));
        world.Destroy(first);
        var third = world.Create();

        Assert.False(world.IsAlive(first));
        Assert.True(world.IsAlive(second));
        Assert.True(world.IsAlive(third));
        Assert.Equal(first.Index, third.Index);
        Assert.NotEqual(first.Version, third.Version);
        Assert.False(world.IsAlive(default));
        Assert.Equal(2, world.EntityCount);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ComponentsAreSetReadAndRemoved()
    {
        using var test = new WorldTest();
        var world = test.World;
        var entity = world.Create(new Position(1, 2), new Velocity(3, 4));

        world.Set(entity, new Health(10));
        world.GetRef<Position>(entity).Value += new Vector2(1, 1);
        world.Remove<Velocity>(entity);

        Assert.Equal(new Vector2(2, 3), world.Get<Position>(entity).Value);
        Assert.Equal(10, world.Get<Health>(entity).Points);
        Assert.False(world.Has<Velocity>(entity));
        Assert.False(world.TryGet<Velocity>(entity, out _));
        Assert.True(world.TryGet<Health>(entity, out var health));
        Assert.Equal(10, health.Points);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void EntitiesWithTheSameComponentsShareATable()
    {
        using var test = new WorldTest();
        var world = test.World;

        _ = world.Create(new Position(1, 2), new Velocity(3, 4));
        var tableCount = world.TableCount;
        _ = world.Create(new Velocity(5, 6), new Position(7, 8));
        var tagged = world.Create(new Position(1, 2));
        world.Add<Frozen>(tagged);
        world.Set(tagged, new Burning(3));

        Assert.Equal(tableCount + 2, world.TableCount);
        Assert.True(world.Has<Frozen>(tagged));
        Assert.True(world.Has<Burning>(tagged));
    }

    [Fact]
    public void ManyEntitiesKeepTheirComponentsWhenOthersAreDestroyed()
    {
        using var test = new WorldTest();
        var world = test.World;
        var entities = new Entity[10_000];
        for (var i = 0; i < entities.Length; i++)
        {
            entities[i] = world.Create(new Position(i, -i), new Health(i));
        }

        for (var i = 0; i < entities.Length; i += 3)
        {
            world.Destroy(entities[i]);
        }

        for (var i = 0; i < entities.Length; i++)
        {
            Assert.Equal(i % 3 != 0, world.IsAlive(entities[i]));
            if (i % 3 != 0)
            {
                Assert.Equal(new Vector2(i, -i), world.Get<Position>(entities[i]).Value);
                Assert.Equal(i, world.Get<Health>(entities[i]).Points);
            }
        }

        Assert.Equal(entities.Length - ((entities.Length + 2) / 3), world.EntityCount);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ComponentsThatDontFragmentKeepTheEntityInItsTable()
    {
        using var test = new WorldTest();
        var world = test.World;
        var entity = world.Create(new Position(1, 2));
        var tableCount = world.TableCount;

        world.Set(entity, new Burning(2));
        world.GetRef<Burning>(entity).Seconds -= 0.5f;

        Assert.Equal(tableCount, world.TableCount);
        Assert.Equal(1.5f, world.Get<Burning>(entity).Seconds);
        world.Destroy(entity);
        var reused = world.Create();
        Assert.False(world.Has<Burning>(reused));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void SingletonsAreSetAndRead()
    {
        using var test = new WorldTest();
        var world = test.World;

        Assert.False(world.HasSingleton<Gravity>());
        world.SetSingleton(new Gravity(9.8f));
        world.GetSingleton<Gravity>().Acceleration += 0.2f;

        Assert.True(world.HasSingleton<Gravity>());
        Assert.Equal(10f, world.GetSingleton<Gravity>().Acceleration, 0.001f);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void UsingTheWorldWrongFailsAChecks()
    {
        using var test = new WorldTest();
        var world = test.World;
        var entity = world.Create(new Position(1, 2));
        var destroyed = world.Create();
        world.Destroy(destroyed);

        world.GetRef<Velocity>(entity).Value = Vector2.One;
        world.Set(destroyed, new Position(3, 4));
        world.Set(entity, new Likes(1));
        world.Set(entity, new Gravity(1));
        _ = world.GetSingleton<Gravity>();

        Assert.Collection(
            test.Problems,
            x => Assert.Contains($"World.GetRef<Velocity> needs an entity with a Velocity, and {entity} has none", x, StringComparison.Ordinal),
            x => Assert.Contains($"World.Set needs an entity that's alive, and {destroyed} was destroyed", x, StringComparison.Ordinal),
            x => Assert.Contains("Likes is a relationship", x, StringComparison.Ordinal),
            x => Assert.Contains("Gravity is a singleton", x, StringComparison.Ordinal),
            x => Assert.Contains("World.GetSingleton<Gravity> needs the singleton to be set", x, StringComparison.Ordinal));
        Assert.Equal(new Vector2(1, 2), world.Get<Position>(entity).Value);
    }

    internal record struct Position(Vector2 Value)
    {
        public Position(float x, float y)
            : this(new Vector2(x, y))
        {
        }
    }

    internal record struct Velocity(Vector2 Value)
    {
        public Velocity(float x, float y)
            : this(new Vector2(x, y))
        {
        }
    }

    internal record struct Health(int Points);

    internal struct Frozen;

    [DontFragment]
    internal record struct Burning(float Seconds);

    [Singleton]
    internal record struct Gravity(float Acceleration);

    [Relationship]
    internal record struct Likes(int Amount);

    internal sealed class WorldTest : IDisposable
    {
        private readonly ProblemLogger _logger = new();

        public WorldTest(int workerThreadCount = 2)
        {
            Jobs = new Jobs(_logger, workerThreadCount, backgroundThreadCount: 1);
            World = new World(Jobs, _logger);
        }

        public Jobs Jobs { get; }

        public World World { get; }

        public IReadOnlyCollection<string> Problems => _logger.Messages;

        public void Dispose()
        {
            World.Dispose();
            Jobs.Dispose();
        }
    }

    internal sealed class ProblemLogger : ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel >= LogLevel.Warning;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Enqueue(formatter(state, exception));
        }
    }
}
