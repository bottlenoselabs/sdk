// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.DnaEngine.Tests.WorldTests;

namespace bottlenoselabs.DnaEngine.Tests;

public sealed partial class TransformTests
{
    private static readonly Matrix4x4 Turned = Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateTranslation(10, 0, 0);
    private static readonly Matrix4x4 Raised = Matrix4x4.CreateTranslation(0, 2, 0);
    private static readonly Matrix4x4 Doubled = Matrix4x4.CreateScale(2);

    [Fact]
    public void ANewTransformLeavesItsEntityWhereItsParentIs()
    {
        Assert.Equal(Matrix4x4.Identity, new Transform3D().Matrix);
        Assert.Equal(Matrix3x2.Identity, new Transform2D().Matrix);
    }

    [Fact]
    public void AnEntityWithoutAParentIsWhereItsTransformSays()
    {
        using var test = new WorldTest();
        var world = test.World;
        var entity = world.Create(new Transform3D(Turned));

        world.RunSystems();

        Assert.Equal(Turned, world.Get<WorldTransform3D>(entity).Matrix);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ChildrenArePlacedFromTheirParents()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create(new Transform3D(Turned));
        var child = world.Create(new Transform3D(Raised));
        var grandchild = world.Create(new Transform3D(Doubled), new Health(1));
        world.SetParent(child, parent);
        world.SetParent(grandchild, child);

        world.RunSystems();

        Assert.Equal(Raised * Turned, world.Get<WorldTransform3D>(child).Matrix);
        Assert.Equal(Doubled * Raised * Turned, world.Get<WorldTransform3D>(grandchild).Matrix);
        var tip = Vector3.Transform(Vector3.UnitX, world.Get<WorldTransform3D>(grandchild).Matrix);
        var expectedTip = Vector3.Transform(new Vector3(2, 2, 0), Turned);
        Assert.True(Vector3.Distance(expectedTip, tip) < 0.0001f, $"{tip} instead of {expectedTip}");
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void MovingAParentMovesItsChildrenInTheSameFrame()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create(new Transform3D());
        var child = world.Create(new Transform3D(Raised));
        world.SetParent(child, parent);
        world.RunSystems();

        world.Set(parent, new Transform3D(Turned));
        world.RunSystems();

        Assert.Equal(Raised * Turned, world.Get<WorldTransform3D>(child).Matrix);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ASystemThatMovesAnEntityMovesItBeforeTheFrameIsDrawn()
    {
        using var test = new WorldTest();
        var world = test.World;
        var parent = world.Create(new Transform3D(), new Health(3));
        var child = world.Create(new Transform3D(Raised));
        world.SetParent(child, parent);
        world.AddSystem(new MoveUpSystem(), SystemPhase.LateUpdate);

        world.RunSystems();

        Assert.Equal(Matrix4x4.CreateTranslation(0, 5, 0), world.Get<WorldTransform3D>(child).Matrix);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void AnEntityWhoseParentHasNoTransformIsPlacedFromTheOrigin()
    {
        using var test = new WorldTest();
        var world = test.World;
        var grandparent = world.Create(new Transform3D(Turned));
        var parent = world.Create(new Health(1));
        var child = world.Create(new Transform3D(Raised));
        world.SetParent(parent, grandparent);
        world.SetParent(child, parent);

        world.RunSystems();

        Assert.Equal(Raised, world.Get<WorldTransform3D>(child).Matrix);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ATransformBringsItsWorldTransformAndTakesItAway()
    {
        using var test = new WorldTest();
        var world = test.World;
        var created = world.Create(new Transform3D(), new Health(1));
        var set = world.Create(new Health(1));
        world.Set(set, new Transform2D());

        Assert.True(world.Has<WorldTransform3D>(created));
        Assert.True(world.Has<WorldTransform2D>(set));
        Assert.False(world.Has<WorldTransform2D>(created));

        world.Remove<Transform3D>(created);
        world.Remove<Transform2D>(set);

        Assert.False(world.Has<WorldTransform3D>(created));
        Assert.False(world.Has<WorldTransform2D>(set));
        Assert.True(world.Has<Health>(created));
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void EntitiesThatASystemCreatesArePlacedInTheSameFrame()
    {
        using var test = new WorldTest();
        var world = test.World;
        for (var i = 0; i < 3; i++)
        {
            _ = world.Create(new Health(i));
        }

        world.AddSystem(new SpawnSystem());
        world.RunSystems();

        var count = new JobData<int>(1);
        world.Run(new CountRaisedSystem { Count = count });
        Assert.Equal(3, count[0]);
        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ChildrenIn2DArePlacedFromTheirParents()
    {
        using var test = new WorldTest();
        var world = test.World;
        var turned = Matrix3x2.CreateRotation(0.7f) * Matrix3x2.CreateTranslation(10, 0);
        var raised = Matrix3x2.CreateTranslation(0, 2);
        var parent = world.Create(new Transform2D(turned));
        var child = world.Create(new Transform2D(raised));
        world.SetParent(child, parent);

        world.RunSystems();

        Assert.Equal(turned, world.Get<WorldTransform2D>(parent).Matrix);
        Assert.Equal(raised * turned, world.Get<WorldTransform2D>(child).Matrix);
        Assert.Empty(test.Problems);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void ManyEntitiesArePlacedTheSameOnAnyNumberOfThreads(int workerThreadCount)
    {
        using var test = new WorldTest(workerThreadCount);
        var world = test.World;
        var expected = new Dictionary<Entity, Matrix4x4>();
        for (var i = 0; i < 2_000; i++)
        {
            var rootMatrix = Matrix4x4.CreateRotationZ(i * 0.01f) * Matrix4x4.CreateTranslation(i, 0, 0);
            var parent = world.Create(new Transform3D(rootMatrix));
            var parentWorld = rootMatrix;
            expected[parent] = parentWorld;
            for (var depth = 1; depth <= 3; depth++)
            {
                var local = Matrix4x4.CreateTranslation(0, depth, i % 5);
                var child = depth == 2 ? world.Create(new Transform3D(local), new Health(i)) : world.Create(new Transform3D(local));
                world.SetParent(child, parent);
                parentWorld = local * parentWorld;
                expected[child] = parentWorld;
                parent = child;
            }
        }

        world.RunSystems();

        foreach (var (entity, matrix) in expected)
        {
            Assert.Equal(matrix, world.Get<WorldTransform3D>(entity).Matrix);
        }

        Assert.Empty(test.Problems);
    }

    [Fact]
    public void ACameraSeesWhatIsInFrontOfIt()
    {
        var camera = new Camera3D();
        var cameraWorld = Matrix4x4.CreateWorld(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitY);

        var viewProjection = camera.GetViewProjection(cameraWorld, 16f / 9);

        var center = Vector4.Transform(Vector3.Zero, viewProjection);
        var right = Vector4.Transform(Vector3.UnitX, viewProjection);
        var behind = Vector4.Transform(new Vector3(0, 0, 20), viewProjection);
        Assert.True(center.W > 0);
        Assert.Equal(0, center.X / center.W, 0.0001f);
        Assert.Equal(0, center.Y / center.W, 0.0001f);
        Assert.InRange(center.Z / center.W, 0, 1);
        Assert.True(right.X / right.W > 0);
        Assert.True(behind.W < 0);
    }

    private partial struct MoveUpSystem : ISystem
    {
        public void Execute(ref Transform3D transform, in Health health)
        {
            transform.Matrix = Matrix4x4.CreateTranslation(0, health.Points, 0);
        }
    }

    private partial struct SpawnSystem : ISystem
    {
        public void Execute(in Health health, WorldChanges changes)
        {
            var entity = changes.Create();
            changes.Set(entity, new Transform3D(Raised));
        }
    }

    private partial struct CountRaisedSystem : ISystem
    {
        public JobData<int> Count;

        public void Execute(in WorldTransform3D transform)
        {
            if (transform.Matrix == Raised)
            {
                Count[0]++;
            }
        }
    }
}
