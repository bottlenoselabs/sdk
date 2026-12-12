// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.DnaEngine.Tests.WorldTests;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class TransformChangeTests
{
    private static readonly Matrix4x4 Turned = Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateTranslation(10, 0, 0);
    private static readonly Matrix4x4 Raised = Matrix4x4.CreateTranslation(0, 2, 0);
    private static readonly Matrix4x4 Doubled = Matrix4x4.CreateScale(2);
    private static readonly Matrix4x4 Mark = Matrix4x4.CreateTranslation(-99, -99, -99);

    [Fact]
    public void AnEntityThatDidntMoveIsntPlacedAgain()
    {
        using var test = new WorldTest();
        var world = test.World;
        var still = world.Create(new Transform3D(Turned));
        var moving = world.Create(new Transform3D(Raised), new Health(1));
        world.RunSystems();

        world.GetRef<WorldTransform3D>(still) = new WorldTransform3D(Mark);
        world.Set(moving, new Transform3D(Doubled));
        world.RunSystems();

        Assert.Equal(Mark, GetWorld(world, still));
        Assert.Equal(Doubled, GetWorld(world, moving));
        Assert.Equal(1, world.PlacedTransformCount);

        world.RunSystems();

        Assert.Equal(0, world.PlacedTransformCount);

        world.Set(still, new Transform3D(Raised));
        world.RunSystems();

        Assert.Equal(Raised, GetWorld(world, still));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void AChildThatDidntMoveIsntPlacedAgainWhenItsParentDidntMoveEither()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create(new Transform3D(Turned));
        var child = world.Create(new Transform3D(Raised), new Health(1));
        var other = world.Create(new Transform3D(Raised), new Frozen());
        world.SetParent(child, parent);
        world.RunSystems();

        world.GetRef<WorldTransform3D>(child) = new WorldTransform3D(Mark);
        world.Set(other, new Transform3D(Doubled));
        world.RunSystems();

        Assert.Equal(Mark, GetWorld(world, child));

        world.Set(parent, new Transform3D(Doubled));
        world.RunSystems();

        Assert.Equal(Raised * Doubled, GetWorld(world, child));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void MovingAnyAncestorMovesAnEntityOfAnotherKind()
    {
        using var test = new WorldTest();
        var world = test.World;
        var grandparent = world.Create(new Transform3D(Turned));
        var parent = world.Create(new Transform3D(Raised), new Health(1));
        var child = world.Create(new Transform3D(Doubled), new Frozen());
        world.SetParent(parent, grandparent);
        world.SetParent(child, parent);
        world.RunSystems();
        Assert.Equal(Doubled * Raised * Turned, GetWorld(world, child));

        world.Set(grandparent, new Transform3D(Doubled));
        world.RunSystems();
        Assert.Equal(Raised * Doubled, GetWorld(world, parent));
        Assert.Equal(Doubled * (Raised * Doubled), GetWorld(world, child));

        world.Set(parent, new Transform3D(Turned));
        world.RunSystems();
        Assert.Equal(Doubled * (Turned * Doubled), GetWorld(world, child));

        world.Set(child, new Transform3D(Raised));
        world.RunSystems();
        Assert.Equal(Raised * (Turned * Doubled), GetWorld(world, child));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void AnEntityThatGetsAnotherParentIsPlacedFromIt()
    {
        using var test = new WorldTest();
        var world = test.World;
        var first = world.Create(new Transform3D(Turned));
        var second = world.Create(new Transform3D(Doubled));
        var child = world.Create(new Transform3D(Raised));
        var grandchild = world.Create(new Transform3D(Raised), new Health(1));
        world.SetParent(child, first);
        world.SetParent(grandchild, child);
        world.RunSystems();
        Assert.Equal(Raised * (Raised * Turned), GetWorld(world, grandchild));

        world.SetParent(child, second);
        world.RunSystems();
        Assert.Equal(Raised * Doubled, GetWorld(world, child));
        Assert.Equal(Raised * (Raised * Doubled), GetWorld(world, grandchild));

        world.RemoveParent(child);
        world.RunSystems();
        Assert.Equal(Raised, GetWorld(world, child));
        Assert.Equal(Raised * Raised, GetWorld(world, grandchild));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void AParentThatLosesOrGetsItsTransformPlacesItsChildrenAgain()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create(new Transform3D(Turned));
        var child = world.Create(new Transform3D(Raised), new Health(1));
        var grandchild = world.Create(new Transform3D(Doubled), new Frozen());
        world.SetParent(child, parent);
        world.SetParent(grandchild, child);
        world.RunSystems();
        Assert.Equal(Doubled * (Raised * Turned), GetWorld(world, grandchild));

        world.Remove<Transform3D>(parent);
        world.RunSystems();
        Assert.Equal(Raised, GetWorld(world, child));
        Assert.Equal(Doubled * Raised, GetWorld(world, grandchild));

        world.Set(parent, new Transform3D(Doubled));
        world.RunSystems();
        Assert.Equal(Raised * Doubled, GetWorld(world, child));
        Assert.Equal(Doubled * (Raised * Doubled), GetWorld(world, grandchild));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void AChildOfAnEntityThatOnlyHasAWorldTransformIsPlacedFromIt()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create(new WorldTransform3D(Turned));
        var child = world.Create(new Transform3D(Raised));
        var grandchild = world.Create(new Transform3D(Doubled), new Health(1));
        world.SetParent(child, parent);
        world.SetParent(grandchild, child);

        world.RunSystems();
        world.RunSystems();

        Assert.Equal(Turned, GetWorld(world, parent));
        Assert.Equal(Raised * Turned, GetWorld(world, child));
        Assert.Equal(Doubled * (Raised * Turned), GetWorld(world, grandchild));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ASystemThatAsksForWorldTransformChangesGoesThroughWhatWasPlacedAgain()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create(new Transform3D(Turned));
        var child = world.Create(new Transform3D(Raised), new Health(0));
        var other = world.Create(new Transform3D(Raised), new Health(0), new Frozen());
        var alone = world.Create(new Transform3D(Raised), new Health(0), new Velocity(0, 0));
        world.SetParent(child, parent);
        world.RunSystems();
        world.Run(new CountPlacedSystem());
        Assert.Equal(new Health(1), world.Get<Health>(child));

        world.RunSystems();
        world.Run(new CountPlacedSystem());
        Assert.Equal(new Health(1), world.Get<Health>(child));

        world.Set(parent, new Transform3D(Doubled));
        world.Set(alone, new Transform3D(Doubled));
        world.RunSystems();
        world.Run(new CountPlacedSystem());
        Assert.Equal(new Health(2), world.Get<Health>(child));
        Assert.Equal(new Health(2), world.Get<Health>(alone));
        Assert.Equal(new Health(1), world.Get<Health>(other));
        Assert.Empty(test.Problems);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 1)]
    [InlineData(1, 2)]
    [InlineData(4, 2)]
    [InlineData(4, 3)]
    public void AHierarchyThatChangesAtRandomIsPlacedLikeOneThatIsPlacedFromTheStart(int workerThreadCount, int seed)
    {
        using var test = new WorldTest(workerThreadCount);
        var hierarchy = new RandomHierarchy(test.World, seed);
        for (var i = 0; i < 1_500; i++)
        {
            hierarchy.Create();
        }

        for (var frame = 0; frame < 200; frame++)
        {
            var changeCount = hierarchy.ChangeAtRandom();
            test.World.RunSystems();
            hierarchy.AssertIsPlaced(frame);
            Assert.InRange(test.World.PlacedTransformCount, 0, changeCount == 0 ? 0 : hierarchy.TransformCount);
        }

        Assert.Empty(test.Problems);
    }

    [Fact]
    public void EntitiesBelowOnesThatMovedArePlacedRightWhenManyThreadsPlaceThem()
    {
        const int familyCount = 200;
        using var test = new WorldTest(workerThreadCount: 4);
        var world = test.World;
        var tops = new Node[familyCount];
        var middles = new Node[familyCount];
        var nodes = new List<Node>();
        for (var family = 0; family < familyCount; family++)
        {
            tops[family] = new Node { HasTransform = true, Local = Matrix4x4.CreateTranslation(family, 0, 0) };
            tops[family].Entity = world.Create(new Transform3D(tops[family].Local));
            middles[family] = new Node { HasTransform = true, Local = Raised, Parent = tops[family] };
            middles[family].Entity = world.Create(new Transform3D(Raised), new Health(family));
            world.SetParent(middles[family].Entity, tops[family].Entity);
            nodes.Add(tops[family]);
            nodes.Add(middles[family]);
            AddBelow(world, middles[family], depth: 1, nodes);
        }

        world.RunSystems();
        Assert.Equal(nodes.Count, world.PlacedTransformCount);

        for (var frame = 1; frame <= 120; frame++)
        {
            if (frame % 3 == 0)
            {
                world.Run(new SlideAllSystem { Amount = frame });
                foreach (var node in nodes)
                {
                    node.Local = node.Local with { M41 = frame };
                }
            }
            else
            {
                world.Run(new SlideFrozenSystem { Amount = frame });
                foreach (var node in nodes)
                {
                    if (node.IsFrozen)
                    {
                        node.Local = node.Local with { M41 = frame };
                    }
                }

                for (var family = 0; family < familyCount; family++)
                {
                    middles[family].Parent = tops[(family + frame) % familyCount];
                    world.SetParent(middles[family].Entity, middles[family].Parent!.Entity);
                }
            }

            world.RunSystems();

            Assert.Equal(frame % 3 == 0 ? nodes.Count : nodes.Count - familyCount, world.PlacedTransformCount);
            foreach (var node in nodes)
            {
                if (GetWorld(world, node.Entity) != node.GetExpectedWorld())
                {
                    Assert.Fail($"In frame {frame}, {node.Entity} is at {GetWorld(world, node.Entity).Translation} instead of {node.GetExpectedWorld().Translation}.");
                }
            }
        }

        Assert.Empty(test.Problems);
    }

    private static void AddBelow(
        World world,
        Node parent,
        int depth,
        List<Node> nodes)
    {
        for (var i = 0; i < 4; i++)
        {
            var node = new Node { HasTransform = true, Local = Matrix4x4.CreateTranslation(0, i, depth), Parent = parent, IsFrozen = depth == 1 };
            node.Entity = depth switch
            {
                1 => world.Create(new Transform3D(node.Local), default(Frozen)),
                2 => world.Create(new Transform3D(node.Local), new Velocity(0, 0)),
                _ => world.Create(new Transform3D(node.Local), new Position(0, 0))
            };
            world.SetParent(node.Entity, parent.Entity);
            nodes.Add(node);
            if (depth < 3)
            {
                AddBelow(world, node, depth + 1, nodes);
            }
        }
    }

    private static Matrix4x4 GetWorld(World world, Entity entity)
    {
        return world.TryGet<WorldTransform3D>(entity, out var transform) ? transform.Matrix : default;
    }

    private partial struct MoveUpSystem : ISystem
    {
        public void Execute(ref Transform3D transform, in Health health)
        {
            transform.Matrix = Matrix4x4.CreateTranslation(0, health.Points, 0);
        }
    }

    private partial struct SlideAllSystem : ISystem
    {
        public float Amount;

        public void Execute(ref Transform3D transform)
        {
            transform.Matrix = transform.Matrix with { M41 = Amount };
        }
    }

    [With<Frozen>]
    private partial struct SlideFrozenSystem : ISystem
    {
        public float Amount;

        public void Execute(ref Transform3D transform)
        {
            transform.Matrix = transform.Matrix with { M41 = Amount };
        }
    }

    [Changed<WorldTransform3D>]
    private partial struct CountPlacedSystem : ISystem
    {
        public void Execute(ref Health health)
        {
            health.Points++;
        }
    }

    private sealed class Node
    {
        public Entity Entity { get; set; }

        public Node? Parent { get; set; }

        public bool HasTransform { get; set; }

        public Matrix4x4 Local { get; set; }

        public int? Health { get; set; }

        public bool IsFrozen { get; set; }

        public Matrix4x4 GetExpectedWorld()
        {
            return Parent is { HasTransform: true } ? Local * Parent.GetExpectedWorld() : Local;
        }

        public bool IsOrIsUnder(Node other)
        {
            for (var node = this; node != null; node = node.Parent)
            {
                if (node == other)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private sealed class RandomHierarchy(World world, int seed)
    {
        private readonly RandomNumbers _random = new(seed);
        private readonly List<Node> _nodes = [];

        public void Create()
        {
            var node = new Node { HasTransform = _random.Next(10) != 0, Local = NextMatrix() };
            node.Entity = node.HasTransform ? world.Create(new Transform3D(node.Local)) : world.Create();
            if (_nodes.Count > 0 && _random.Next(10) < 7)
            {
                node.Parent = NextNode();
                world.SetParent(node.Entity, node.Parent.Entity);
            }

            _nodes.Add(node);
            if (_random.Next(3) == 0)
            {
                SwitchHealth(node);
            }

            if (_random.Next(4) == 0)
            {
                SwitchFrozen(node);
            }
        }

        public int TransformCount => _nodes.Count(x => x.HasTransform);

        public int ChangeAtRandom()
        {
            var changeCount = _random.Next(6);
            for (var i = 0; i < changeCount; i++)
            {
                Change(NextNode());
            }

            return changeCount;
        }

        public void AssertIsPlaced(int frame)
        {
            foreach (var node in _nodes)
            {
                var hasWorld = world.TryGet<WorldTransform3D>(node.Entity, out var transform);
                Assert.Equal(node.HasTransform, hasWorld);
                if (hasWorld && transform.Matrix != node.GetExpectedWorld())
                {
                    Assert.Fail($"In frame {frame}, {node.Entity} is at {transform.Matrix.Translation} instead of {node.GetExpectedWorld().Translation}.");
                }
            }
        }

        private void Change(Node node)
        {
            switch (_random.Next(12))
            {
                case 0 or 1 when node.HasTransform:
                    node.Local = NextMatrix();
                    world.Set(node.Entity, new Transform3D(node.Local));
                    break;
                case 2 when node.HasTransform:
                    node.Local = NextMatrix();
                    world.GetRef<Transform3D>(node.Entity).Matrix = node.Local;
                    break;
                case 3 or 4:
                    var parent = NextNode();
                    if (!parent.IsOrIsUnder(node))
                    {
                        node.Parent = parent;
                        world.SetParent(node.Entity, parent.Entity);
                    }

                    break;
                case 5:
                    node.Parent = null;
                    world.RemoveParent(node.Entity);
                    break;
                case 6 when node.HasTransform:
                    node.HasTransform = false;
                    world.Remove<Transform3D>(node.Entity);
                    break;
                case 6:
                    node.HasTransform = true;
                    node.Local = NextMatrix();
                    world.Set(node.Entity, new Transform3D(node.Local));
                    break;
                case 7:
                    SwitchHealth(node);
                    break;
                case 8:
                    SwitchFrozen(node);
                    break;
                case 9:
                    Create();
                    break;
                case 10:
                    Destroy(node);
                    break;
                case 11:
                    MoveUp();
                    break;
                default:
                    break;
            }
        }

        private void SwitchHealth(Node node)
        {
            if (node.Health == null)
            {
                node.Health = _random.Next(100);
                world.Set(node.Entity, new Health(node.Health.Value));
            }
            else
            {
                node.Health = null;
                world.Remove<Health>(node.Entity);
            }
        }

        private void SwitchFrozen(Node node)
        {
            node.IsFrozen = !node.IsFrozen;
            if (node.IsFrozen)
            {
                world.Add<Frozen>(node.Entity);
            }
            else
            {
                world.Remove<Frozen>(node.Entity);
            }
        }

        private void Destroy(Node node)
        {
            if (_nodes.Count < 200)
            {
                return;
            }

            world.Destroy(node.Entity);
            _ = _nodes.RemoveAll(x => x.IsOrIsUnder(node));
        }

        private void MoveUp()
        {
            if (_random.Next(2) == 0)
            {
                world.Run(new MoveUpSystem());
            }
            else
            {
                _ = world.Schedule(new MoveUpSystem());
            }

            foreach (var node in _nodes)
            {
                if (node is { HasTransform: true, Health: { } health })
                {
                    node.Local = Matrix4x4.CreateTranslation(0, health, 0);
                }
            }
        }

        private Node NextNode()
        {
            return _nodes[_random.Next(_nodes.Count)];
        }

        private Matrix4x4 NextMatrix()
        {
            var turn = Matrix4x4.CreateRotationY(_random.NextSingle() * MathF.Tau);
            var move = Matrix4x4.CreateTranslation(_random.Next(-50, 50), _random.Next(-50, 50), _random.Next(-50, 50));
            return turn * move;
        }
    }
}
