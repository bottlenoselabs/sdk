// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

public sealed partial class GpuModelHandleTests
{
    [Fact]
    public void AModelStopsWorkingOnceItsUnloadedAndItsPlaceIsUsedAgain()
    {
        var model = Add("Worm.glb");
        Assert.True(model.IsLoaded);
        Assert.Equal("Worm.glb", model.AssetPath);
        Assert.Equal(["Stretch", "Wiggle"], model.Animations.ToArray().Select(animation => animation.Name).Order());

        model.Unload();
        var next = Add("Jelly.glb");

        Assert.False(model.IsLoaded);
        Assert.True(model.Animations.IsEmpty);
        Assert.Equal(string.Empty, model.AssetPath);
        Assert.Equal(model.Index, next.Index);
        Assert.NotEqual(model.Version, next.Version);
        Assert.Equal("Jelly.glb", next.AssetPath);
        Assert.False(default(GpuModel).IsLoaded);
        next.Unload();
    }

    [Fact]
    public void UnloadingAModelDestroysItsPoses()
    {
        var model = Add("Worm.glb");
        var pose = model.CreatePose();
        Assert.True(pose.IsCreated);
        Assert.Equal(model, pose.Model);

        model.Unload();

        Assert.False(pose.IsCreated);
        Assert.False(model.CreatePose().IsValid);
    }

    [Fact]
    public void ADestroyedPoseStopsWorkingAndItsPlaceIsUsedAgain()
    {
        var model = Add("Worm.glb");
        var first = model.CreatePose();
        first.Destroy();
        var second = model.CreatePose();

        Assert.False(first.IsCreated);
        Assert.True(second.IsCreated);
        Assert.Equal(first.Index, second.Index);
        Assert.NotEqual(first.Version, second.Version);
        model.Unload();
    }

    [Fact]
    public void AnimationsAndMorphTargetsAreFoundByNameOnceAndSetByWhatWasFound()
    {
        var source = TestModels.Read("Jelly.glb");
        var model = Add("Jelly.glb");
        Assert.True(model.TryGetAnimation("Wobble", out var wobble));
        Assert.Equal("Wobble", wobble.Name);
        Assert.Equal(model, wobble.Model);
        Assert.False(model.TryGetAnimation("Jump", out _));
        Assert.True(model.TryGetMorphTarget("Lean", out var lean));
        Assert.False(model.TryGetMorphTarget("Jump", out _));

        var pose = model.CreatePose();
        pose.BlendAnimation(wobble, TimeSpan.FromSeconds(0.5), 0.5f);
        pose.SetMorphTarget(lean, 1);

        var expected = source.CreatePose();
        Assert.True(expected.TryBlend("Wobble", TimeSpan.FromSeconds(0.5), 0.5f, true));
        Assert.True(expected.TrySetMorphTarget("Lean", 1));
        Assert.Equal(GetMorphOffsets(expected, source.MorphOffsetCount), GetMorphOffsets(pose, source.MorphOffsetCount));
        model.Unload();
    }

    [Fact]
    public void AnAnimationOfAnotherModelLeavesThePoseAsItIs()
    {
        var worm = Add("Worm.glb");
        var jelly = Add("Jelly.glb");
        Assert.True(jelly.TryGetAnimation("Wobble", out var wobble));
        var pose = worm.CreatePose();
        var atRest = GetJoints(pose, 4);

        pose.SetAnimation(wobble, TimeSpan.FromSeconds(0.5));

        Assert.Equal(atRest, GetJoints(pose, 4));
        worm.Unload();
        jelly.Unload();
    }

    [Fact]
    public void APoseSaysWhereItsPartsAre()
    {
        var source = TestModels.Read("Worm.glb");
        var model = Add("Worm.glb");
        Assert.True(model.TryGetAnimation("Wiggle", out var wiggle));
        var pose = model.CreatePose();
        pose.GetPartBounds(0, out var restMin, out var restMax);
        Assert.Equal(source.Parts[0].BoundsMin, restMin);
        Assert.Equal(source.Parts[0].BoundsMax, restMax);

        pose.SetAnimation(wiggle, TimeSpan.FromSeconds(0.25));
        pose.GetPartBounds(0, out var bentMin, out var bentMax);
        var expected = source.CreatePose();
        Assert.True(expected.TryBlend("Wiggle", TimeSpan.FromSeconds(0.25), 1, true));
        Assert.Equal(expected.GetPartBounds(0), new GltfBounds(bentMin, bentMax));
        Assert.NotEqual(restMax, bentMax);

        pose.Reset();
        pose.GetPartBounds(0, out var resetMin, out var resetMax);
        Assert.Equal((restMin, restMax), (resetMin, resetMax));

        pose.GetPartBounds(source.Parts.Length, out var missingMin, out var missingMax);
        Assert.Equal((Vector3.Zero, Vector3.Zero), (missingMin, missingMax));
        model.Unload();
        pose.GetPartBounds(0, out var unloadedMin, out var unloadedMax);
        Assert.Equal((Vector3.Zero, Vector3.Zero), (unloadedMin, unloadedMax));
    }

    [Fact]
    public void PosingMakesNoGarbage()
    {
        var model = Add("Worm.glb");
        Assert.True(model.TryGetAnimation("Wiggle", out var wiggle));
        Assert.True(model.TryGetAnimation("Stretch", out var stretch));
        var pose = model.CreatePose();
        var joints = new GpuModelJoint[4];
        Pose(0);

        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            Pose(i);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - start);
        model.Unload();

        void Pose(int i)
        {
            pose.SetAnimation(wiggle, TimeSpan.FromMilliseconds(i));
            pose.BlendAnimation(stretch, TimeSpan.FromMilliseconds(i), 0.5f);
            _ = GpuModelStore.TryGetPose(pose, out var data);
            data!.Pose.GetJoints(joints);
            pose.GetPartBounds(0, out _, out _);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void ASystemPosesModelsOnAllCoresAsTheyArePosedOneByOne(int workerThreadCount)
    {
        var source = TestModels.Read("Worm.glb");
        var model = Add("Worm.glb");
        Assert.True(model.TryGetAnimation("Wiggle", out var wiggle));
        using var jobs = new Jobs(NullLogger.Instance, workerThreadCount, backgroundThreadCount: 1);
        using var world = new World(jobs, NullLogger.Instance);
        var poses = new GpuModelPose[2_000];
        for (var i = 0; i < poses.Length; i++)
        {
            poses[i] = model.CreatePose();
            _ = world.Create(new Animator(poses[i], wiggle, TimeSpan.FromMilliseconds(i)));
        }

        world.SetSingleton(new FrameTime(TimeSpan.FromSeconds(0.1)));
        world.Schedule(new AnimateSystem()).Wait();

        var expected = source.CreatePose();
        for (var i = 0; i < poses.Length; i++)
        {
            Assert.True(expected.TryBlend("Wiggle", TimeSpan.FromMilliseconds(i) + TimeSpan.FromSeconds(0.1), 1, true));
            Assert.Equal(GetJoints(expected, source.Joints.Length), GetJoints(poses[i], source.Joints.Length));
        }

        model.Unload();
    }

    private static GpuModel Add(string file)
    {
        return GpuModelStore.Add(CreateData(file));
    }

    private static GpuModelData CreateData(string file)
    {
        return new GpuModelData(null!, null, NullLogger.Instance, file, TestModels.Read(file));
    }

    private static GpuModelJoint[] GetJoints(GpuModelPose pose, int count)
    {
        Assert.True(GpuModelStore.TryGetPose(pose, out var data));
        return GetJoints(data.Pose, count);
    }

    private static GpuModelJoint[] GetJoints(GltfPose pose, int count)
    {
        var joints = new GpuModelJoint[count];
        pose.GetJoints(joints);
        return joints;
    }

    private static GpuModelMorphOffset[] GetMorphOffsets(GpuModelPose pose, int count)
    {
        Assert.True(GpuModelStore.TryGetPose(pose, out var data));
        return GetMorphOffsets(data.Pose, count);
    }

    private static GpuModelMorphOffset[] GetMorphOffsets(GltfPose pose, int count)
    {
        var offsets = new GpuModelMorphOffset[count];
        pose.GetMorphOffsets(offsets);
        return offsets;
    }

    private record struct Animator(
        GpuModelPose Pose,
        GpuModelAnimation Animation,
        TimeSpan Time);

    private partial struct AnimateSystem : ISystem
    {
        public void Execute(ref Animator animator, in FrameTime time)
        {
            animator.Time += time.DeltaTime;
            animator.Pose.SetAnimation(animator.Animation, animator.Time);
        }
    }
}
