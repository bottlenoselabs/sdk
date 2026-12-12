// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using static bottlenoselabs.DnaEngine.Tests.WorldTests;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class RelationshipTests
{
    [Fact]
    public void ChildrenAreKeptInTheOrderTheyWereAdded()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create();
        var children = new[] { world.Create(), world.Create(), world.Create() };

        foreach (var child in children)
        {
            world.SetParent(child, parent);
        }

        Assert.Equal(children, ListChildren(world, parent));
        Assert.Equal(parent, world.GetParent(children[1]));
        Assert.Equal(parent, world.Get<Parent>(children[1]).Value);
        Assert.Equal(1, world.GetDepth(children[2]));
        Assert.Equal(0, world.GetDepth(parent));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ChildrenStayInOrderWhenOnesInTheMiddleGo()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create();
        var children = new[] { world.Create(), world.Create(), world.Create(), world.Create() };
        foreach (var child in children)
        {
            world.SetParent(child, parent);
        }

        world.RemoveParent(children[1]);
        world.Destroy(children[2]);
        Assert.Equal([children[0], children[3]], ListChildren(world, parent));

        world.Destroy(children[0]);
        var last = world.Create();
        world.SetParent(last, parent);
        world.SetParent(children[1], parent);

        Assert.Equal([children[3], last, children[1]], ListChildren(world, parent));
        Assert.Equal(3, world.GetChildren(parent).Count);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void MovingAChildChangesItsParentAndTheDepthsBelowIt()
    {
        using var test = new WorldTest();
        var world = test.World;
        var first = world.Create();
        var second = world.Create();
        var child = world.Create(new Health(1));
        var grandchild = world.Create();
        world.SetParent(child, first);
        world.SetParent(grandchild, child);
        world.SetParent(second, first);

        world.SetParent(child, second);

        Assert.Equal([second], ListChildren(world, first));
        Assert.Equal([child], ListChildren(world, second));
        Assert.Equal(3, world.GetDepth(grandchild));
        Assert.Equal(1, world.Get<Health>(child).Points);

        world.RemoveParent(child);

        Assert.False(world.Has<Parent>(child));
        Assert.Equal(0, world.GetChildren(second).Count);
        Assert.Equal(1, world.GetDepth(grandchild));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void DestroyingAParentDestroysEverythingBelowIt()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create();
        var child = world.Create();
        var grandchild = world.Create();
        var other = world.Create();
        world.SetParent(child, parent);
        world.SetParent(grandchild, child);

        world.Destroy(parent);

        Assert.False(world.IsAlive(child));
        Assert.False(world.IsAlive(grandchild));
        Assert.True(world.IsAlive(other));
        Assert.Equal(1, world.EntityCount);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void AnEntityCantBeAParentOfItsOwnParents()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create();
        var child = world.Create();
        world.SetParent(child, parent);

        world.SetParent(parent, child);
        world.SetParent(parent, parent);

        Assert.Equal(2, test.Problems.Count);
        Assert.All(test.Problems, x => Assert.Contains("World.SetParent can't make", x, StringComparison.Ordinal));
        Assert.False(world.GetParent(parent).IsValid);
    }

    [Fact]
    public void ARelationshipHasTargetsAndSources()
    {
        using var test = new WorldTest();
        var world = test.World;
        var alice = world.Create();
        var bob = world.Create();
        var carol = world.Create();

        world.Set(alice, bob, new Likes(3));
        world.Add<Likes>(alice, carol);
        world.Add<Likes>(carol, bob);
        world.GetRef<Likes>(alice, bob).Amount++;

        Assert.Equal([bob, carol], world.GetTargets<Likes>(alice).ToArray());
        Assert.Equal([alice, carol], world.GetSources<Likes>(bob).ToArray());
        Assert.True(world.Has<Likes>(alice, carol));
        Assert.False(world.Has<Likes>(bob, alice));
        Assert.Equal(4, world.Get<Likes>(alice, bob).Amount);

        world.Remove<Likes>(alice, bob);

        Assert.Equal([carol], world.GetTargets<Likes>(alice).ToArray());
        Assert.Equal([carol], world.GetSources<Likes>(bob).ToArray());
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void AnExclusiveRelationshipHasOneTarget()
    {
        using var test = new WorldTest();
        var world = test.World;
        var hunter = world.Create();
        var first = world.Create();
        var second = world.Create();

        world.Add<Hunts>(hunter, first);
        world.Add<Hunts>(hunter, second);

        Assert.Equal([second], world.GetTargets<Hunts>(hunter).ToArray());
        Assert.Empty(world.GetSources<Hunts>(first).ToArray());
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void DestroyingATargetRemovesItsRelationshipsOrItsSources()
    {
        using var test = new WorldTest();
        var world = test.World;
        var sun = world.Create();
        var planet = world.Create();
        var moon = world.Create();
        var astronomer = world.Create();
        world.Add<Orbits>(planet, sun);
        world.Add<Orbits>(moon, planet);
        world.Add<Likes>(astronomer, sun);
        world.Add<Likes>(astronomer, moon);

        world.Destroy(sun);

        Assert.False(world.IsAlive(planet));
        Assert.False(world.IsAlive(moon));
        Assert.True(world.IsAlive(astronomer));
        Assert.Empty(world.GetTargets<Likes>(astronomer).ToArray());
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void DestroyingASourceRemovesItFromItsTargets()
    {
        using var test = new WorldTest();
        var world = test.World;
        var fan = world.Create();
        var star = world.Create();
        world.Add<Likes>(fan, star);

        world.Destroy(fan);

        Assert.Empty(world.GetSources<Likes>(star).ToArray());
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void JobsReadTheHierarchy()
    {
        using var test = new WorldTest(workerThreadCount: 3);
        var world = test.World;
        var parent = world.Create(new Health(100));
        for (var i = 0; i < 500; i++)
        {
            var child = world.Create(new Health(i));
            world.SetParent(child, parent);
        }

        world.Schedule(new CountSiblingsSystem { Hierarchy = world.Hierarchy }).Wait();

        foreach (var child in world.GetChildren(parent))
        {
            Assert.Equal(500, world.Get<Health>(child).Points);
        }

        Assert.Equal(100, world.Get<Health>(parent).Points);
        Assert.Empty(test.Problems);
    }

    private static List<Entity> ListChildren(World world, Entity parent)
    {
        var children = new List<Entity>();
        foreach (var child in world.GetChildren(parent))
        {
            children.Add(child);
        }

        return children;
    }

    [Relationship(IsExclusive = true)]
    internal struct Hunts;

    [Relationship(IsDestroyedWithTarget = true)]
    internal struct Orbits;

    [With<Parent>]
    private partial struct CountSiblingsSystem : ISystem
    {
        public ReadOnlyHierarchy Hierarchy;

        public void Execute(Entity entity, ref Health health)
        {
            health.Points = Hierarchy.GetChildren(Hierarchy.GetParent(entity)).Count;
        }
    }
}
