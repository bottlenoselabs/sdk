// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

public sealed class GltfPartBoundsTests
{
    private const float Tolerance = 0.0001f;
    private static readonly GltfTransform Rest = new(Vector3.Zero, Quaternion.Identity, Vector3.One);
    private static readonly float[] MorphWeights = [-1.5f, 0, 0.5f, 2];

    [Theory]
    [InlineData("Crate.glb")]
    [InlineData("Jelly.glb")]
    [InlineData("Textured.glb")]
    [InlineData("Worm.glb")]
    public void AtRestTheBoxOfAPartIsExactlyAroundIt(string name)
    {
        var model = TestModels.Read(name);
        var pose = model.CreatePose();
        var boxes = GetPartBounds(model, pose);
        for (var i = 0; i < boxes.Length; i++)
        {
            var part = model.Parts[i];
            Assert.Equal(new GltfBounds(part.BoundsMin, part.BoundsMax), boxes[i]);

            var exact = GetExactBounds(model, pose, part);
            Assert.True(Vector3.Distance(exact.Min, boxes[i].Min) < Tolerance, $"{name}, part {part.Name}: {boxes[i]} and {exact}");
            Assert.True(Vector3.Distance(exact.Max, boxes[i].Max) < Tolerance, $"{name}, part {part.Name}: {boxes[i]} and {exact}");
        }
    }

    [Fact]
    public void APoseThatIsResetHasTheBoxesOfRestAgain()
    {
        var model = TestModels.Read("Worm.glb");
        var pose = model.CreatePose();
        var atRest = GetPartBounds(model, pose);
        Assert.True(pose.TryBlend("Wiggle", TimeSpan.FromSeconds(0.25), 1, true));
        Assert.NotEqual(atRest, GetPartBounds(model, pose));

        pose.Reset();
        Assert.Equal(atRest, GetPartBounds(model, pose));
    }

    [Fact]
    public void AMorphTargetThatIsSetToWhatItWasLeavesTheBoxesOfRest()
    {
        var model = TestModels.Read("Jelly.glb");
        var pose = model.CreatePose();
        var atRest = GetPartBounds(model, pose);
        Assert.True(pose.TrySetMorphTarget("Lean", 0.25f));
        Assert.Equal(atRest, GetPartBounds(model, pose));

        Assert.True(pose.TrySetMorphTarget("Lean", 1));
        Assert.NotEqual(atRest, GetPartBounds(model, pose));
    }

    [Theory]
    [InlineData("Crate.glb")]
    [InlineData("Jelly.glb")]
    [InlineData("Textured.glb")]
    [InlineData("Worm.glb")]
    public void TheBoxesOfBonesAreAroundAPartAtRest(string name)
    {
        var model = TestModels.Read(name);
        var pose = model.CreatePose();
        for (var i = 0; i < model.Parts.Length; i++)
        {
            var part = model.Parts[i];
            var box = pose.GetPartBoundsOfJoints(i);
            foreach (var position in GetPositions(model, pose, part))
            {
                Assert.True(IsInside(box, position), $"{name}, part {part.Name}: {position} is outside of {box}");
            }
        }
    }

    [Theory]
    [InlineData("Jelly.glb")]
    [InlineData("Worm.glb")]
    public void InAnAnimationEveryVertexIsInTheBoxOfItsPart(string name)
    {
        var model = TestModels.Read(name);
        var pose = model.CreatePose();
        Assert.NotEmpty(model.Animations);
        foreach (var animation in model.Animations)
        {
            for (var step = -2; step <= 12; step++)
            {
                var time = animation.Duration * (step / 8.0);
                pose.Reset();
                Assert.True(pose.TryBlend(animation.Name, time, 1, true));
                AssertVerticesAreInBoxes(model, pose);

                pose.Reset();
                Assert.True(pose.TryBlend(animation.Name, time, 0.5f, false));
                AssertVerticesAreInBoxes(model, pose);
            }
        }
    }

    [Fact]
    public void WithMorphTargetsOfAnyWeightEveryVertexIsInTheBoxOfItsPart()
    {
        var model = TestModels.Read("Jelly.glb");
        var pose = model.CreatePose();
        var targets = pose.Rig.MorphTargets;
        Assert.True(targets.Length >= 2);
        foreach (var first in MorphWeights)
        {
            foreach (var second in MorphWeights)
            {
                Assert.True(pose.TrySetMorphTarget(targets[0], first));
                Assert.True(pose.TrySetMorphTarget(targets[1], second));
                AssertVerticesAreInBoxes(model, pose);
            }
        }
    }

    [Fact]
    public void ABoxFollowsItsPartAndStaysCloseToIt()
    {
        var model = TestModels.Read("Worm.glb");
        var pose = model.CreatePose();
        var atRest = GetPartBounds(model, pose)[0];
        Assert.True(pose.TryBlend("Wiggle", TimeSpan.FromSeconds(0.25), 1, true));
        var bent = GetPartBounds(model, pose)[0];
        Assert.NotEqual(atRest, bent);

        var exact = GetExactBounds(model, pose, model.Parts[0]);
        var size = exact.Max - exact.Min;
        var looseness = Vector3.Max(exact.Min - bent.Min, bent.Max - exact.Max) / MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        Assert.True(
            looseness.X < 0.25f && looseness.Y < 0.25f && looseness.Z < 0.25f,
            $"The box {bent} is much larger than the part, which is {exact}");
    }

    [Fact]
    public void ABoxIsOnlyAsLargeAsItsMorphTargetsMakeIt()
    {
        var model = TestModels.Read("Jelly.glb");
        var pose = model.CreatePose();
        var jelly = model.Parts.Select((part, index) => (part, index)).First(pair => pair.part.Name == "Jelly").index;
        var targets = pose.Rig.MorphTargets;
        Assert.True(pose.TrySetMorphTarget(targets[0], 0));
        Assert.True(pose.TrySetMorphTarget(targets[1], 0));
        var plain = GetPartBounds(model, pose)[jelly];
        Assert.True(pose.TrySetMorphTarget(targets[1], 2));
        var morphed = GetPartBounds(model, pose)[jelly];
        Assert.True(IsInside(morphed, plain.Min) && IsInside(morphed, plain.Max));
        Assert.NotEqual(plain, morphed);

        Assert.True(pose.TrySetMorphTarget(targets[1], 0));
        Assert.Equal(plain, GetPartBounds(model, pose)[jelly]);
    }

    [Fact]
    public void WeightsThatWereRoundedUpStayInTheBox()
    {
        var far = new Vector3(4000, -4000, 4000);
        GltfNode[] nodes =
        [
            new(-1, Rest with { Translation = far }, null),
            new(-1, Rest with { Translation = far }, null),
            new(-1, Rest with { Translation = far }, null),
            new(-1, Rest with { Translation = far }, null)
        ];
        GltfJoint[] joints = [.. Enumerable.Range(0, 4).Select(node => new GltfJoint(node, Matrix4x4.Identity))];
        var corner = new Vector3(1, -1, 1);
        var box = new GltfBounds(-Vector3.One, Vector3.One);
        var vertex = new GpuModelVertex
        {
            Position = corner,
            Joints = new UShort4(0, 1, 2, 3),
            Weights = new UShort4(16384, 16384, 16384, 16384)
        };
        var part = new GltfPart("Part", new GltfMaterial(), Matrix4x4.Identity, 0, 1, 0, 0) { JointBoxCount = 4 };
        var model = new GltfModel([[vertex]], [[0]], [part], Vector3.Zero, Vector3.Zero, [], [], nodes, [0, 1, 2, 3], joints, [], [], [])
        {
            JointBoxes = [.. Enumerable.Range(0, 4).Select(joint => new GltfJointBox(joint, box))]
        };

        var pose = model.CreatePose();
        var position = GetPositions(model, pose, part).Single();
        Assert.True(position.X > far.X + corner.X, $"The vertex is at {position}");
        var partBox = pose.GetPartBoundsOfJoints(0);
        Assert.True(IsInside(partBox, position, 0), $"{position} is outside of {partBox}");
    }

    [Fact]
    public void AMovedBoxIsAroundAllOfItsCorners()
    {
        var box = new GltfBounds(new Vector3(-1, 0, 2), new Vector3(3, 0.5f, 4));
        var matrix = Matrix4x4.CreateScale(2, -1, 0.5f) *
                     Matrix4x4.CreateFromYawPitchRoll(0.7f, -1.1f, 2.3f) *
                     Matrix4x4.CreateTranslation(10, -20, 30);
        var moved = box.MovedBy(matrix);
        var exact = GltfBounds.Empty;
        for (var corner = 0; corner < 8; corner++)
        {
            var position = new Vector3(
                (corner & 1) == 0 ? box.Min.X : box.Max.X,
                (corner & 2) == 0 ? box.Min.Y : box.Max.Y,
                (corner & 4) == 0 ? box.Min.Z : box.Max.Z);
            exact = exact.With(Vector3.Transform(position, matrix));
        }

        Assert.True(Vector3.Distance(exact.Min, moved.Min) < Tolerance, $"{moved} and {exact}");
        Assert.True(Vector3.Distance(exact.Max, moved.Max) < Tolerance, $"{moved} and {exact}");
    }

    [Fact]
    public void ABoxWithNothingInItIsEmpty()
    {
        Assert.True(GltfBounds.Empty.IsEmpty);
        Assert.False(GltfBounds.Empty.With(Vector3.One).IsEmpty);
        Assert.Equal(new GltfBounds(Vector3.One, Vector3.One), GltfBounds.Empty.With(Vector3.One));
        Assert.True(GltfBounds.Empty.GrownByRoundedWeights().IsEmpty);
    }

    private static void AssertVerticesAreInBoxes(GltfModel model, GltfPose pose)
    {
        var boxes = GetPartBounds(model, pose);
        for (var i = 0; i < boxes.Length; i++)
        {
            var part = model.Parts[i];
            foreach (var position in GetPositions(model, pose, part))
            {
                Assert.True(IsInside(boxes[i], position), $"Part {part.Name}: {position} is outside of {boxes[i]}");
            }
        }
    }

    private static GltfBounds GetExactBounds(
        GltfModel model,
        GltfPose pose,
        GltfPart part)
    {
        var exact = GltfBounds.Empty;
        foreach (var position in GetPositions(model, pose, part))
        {
            exact = exact.With(position);
        }

        return exact;
    }

    private static GltfBounds[] GetPartBounds(GltfModel model, GltfPose pose)
    {
        var boxes = new GltfBounds[model.Parts.Length];
        pose.GetPartBounds(boxes);
        return boxes;
    }

    private static List<Vector3> GetPositions(
        GltfModel model,
        GltfPose pose,
        GltfPart part)
    {
        var joints = new GpuModelJoint[model.Joints.Length];
        pose.GetJoints(joints);
        var offsets = new GpuModelMorphOffset[model.MorphOffsetCount];
        pose.GetMorphOffsets(offsets);
        var positions = new List<Vector3>();
        foreach (var index in model.Indices.AsSpan(part.FirstIndex, part.IndexCount))
        {
            var vertex = model.Vertices[index];
            var morphed = vertex.Position + offsets[part.FirstMorphVertex + vertex.MorphVertex].Position;
            var position =
                (Transform(joints[part.FirstJoint + vertex.Joints.X], morphed) * vertex.Weights.X) +
                (Transform(joints[part.FirstJoint + vertex.Joints.Y], morphed) * vertex.Weights.Y) +
                (Transform(joints[part.FirstJoint + vertex.Joints.Z], morphed) * vertex.Weights.Z) +
                (Transform(joints[part.FirstJoint + vertex.Joints.W], morphed) * vertex.Weights.W);
            positions.Add(position / ushort.MaxValue);
        }

        return positions;
    }

    private static Vector3 Transform(in GpuModelJoint joint, Vector3 position)
    {
        var column = new Vector4(position, 1);
        return new Vector3(Vector4.Dot(joint.X, column), Vector4.Dot(joint.Y, column), Vector4.Dot(joint.Z, column));
    }

    private static bool IsInside(
        GltfBounds box,
        Vector3 position,
        float tolerance = Tolerance)
    {
        var margin = new Vector3(tolerance);
        return Vector3.GreaterThanOrEqualAll(position, box.Min - margin) && Vector3.LessThanOrEqualAll(position, box.Max + margin);
    }
}
