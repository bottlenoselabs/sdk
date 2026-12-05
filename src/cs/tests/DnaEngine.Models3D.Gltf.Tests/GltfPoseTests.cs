// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

/// <summary>
///     Animating models, without a GPU: the vertices are moved here the way the vertex shader does it.
/// </summary>
public sealed class GltfPoseTests
{
    private static readonly GltfTransform Rest = new(Vector3.Zero, Quaternion.Identity, Vector3.One);
    private static readonly Quaternion QuarterTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);

    [Fact]
    public void ACharacterAtRestIsAsItWasMade()
    {
        var model = ReadWorm();
        var positions = GetPositions(model, new GltfPose(model));
        for (var i = 0; i < positions.Length; i++)
        {
            AssertClose(model.Vertices[i].Position, positions[i]);
        }
    }

    [Fact]
    public void StretchScalesTheWholeCharacter()
    {
        // Halfway through, Worm.model.cs scales the skeleton by (0.8, 0.8, 1.5), where up is Z. Here it's Y
        var model = ReadWorm();
        var pose = new GltfPose(model);
        Assert.True(pose.TryBlend("Stretch", TimeSpan.FromSeconds(0.5), 1, true));
        var positions = GetPositions(model, pose);
        for (var i = 0; i < positions.Length; i++)
        {
            AssertClose(model.Vertices[i].Position * new Vector3(0.8f, 1.5f, 0.8f), positions[i]);
        }
    }

    [Fact]
    public void WiggleBendsTheCharacterAndLoops()
    {
        var model = ReadWorm();
        var pose = new GltfPose(model);
        Assert.True(pose.TryBlend("Wiggle", TimeSpan.FromSeconds(0.25), 1, true));
        var positions = GetPositions(model, pose);
        Assert.True(positions.Zip(model.Vertices, (position, vertex) => Vector3.Distance(position, vertex.Position)).Max() > 0.3f);

        // Wiggle turns the bones around Blender's X, which is X here too: nothing moves sideways
        Assert.All(positions.Zip(model.Vertices), pair => Assert.Equal(pair.Second.Position.X, pair.First.X, 0.001f));

        Assert.True(pose.TryBlend("Wiggle", TimeSpan.FromSeconds(7.25), 1, true));
        Assert.All(GetPositions(model, pose).Zip(positions), pair => AssertClose(pair.Second, pair.First));
    }

    [Fact]
    public void AnAnimationLeavesNothingOfThePreviousOne()
    {
        var model = ReadWorm();
        var (pose, expected) = (new GltfPose(model), new GltfPose(model));
        Assert.True(pose.TryBlend("Stretch", TimeSpan.FromSeconds(0.5), 1, true));
        Assert.True(pose.TryBlend("Wiggle", TimeSpan.FromSeconds(0.1), 1, true));
        Assert.True(expected.TryBlend("Wiggle", TimeSpan.FromSeconds(0.1), 1, true));
        Assert.Equal(GetPositions(model, expected), GetPositions(model, pose));
        Assert.False(pose.TryBlend("Jump", TimeSpan.Zero, 1, true));

        pose.Reset();
        Assert.Equal(GetPositions(model, new GltfPose(model)), GetPositions(model, pose));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(0.5, 5)]
    [InlineData(2, 15)]
    [InlineData(3, 20)]
    [InlineData(9, 20)]
    public void MovesInStraightLinesAndStopsAtTheEnds(double time, float expected)
    {
        var channel = CreateChannel(GltfProperty.Translation, GltfInterpolation.Linear, [0, 1, 3], [0, 10, 20]);
        AssertClose(new Vector3(expected, 0, 0), Move(Vector3.Zero, time, 1, false, channel));
    }

    [Theory]
    [InlineData(3.5, 5)]
    [InlineData(-2.5, 5)]
    [InlineData(3, 0)]
    public void Loops(double time, float expected)
    {
        var channel = CreateChannel(GltfProperty.Translation, GltfInterpolation.Linear, [0, 1, 3], [0, 10, 20]);
        AssertClose(new Vector3(expected, 0, 0), Move(Vector3.Zero, time, 1, true, channel));
    }

    [Fact]
    public void StepsStayUntilTheNextKeyframe()
    {
        var channel = CreateChannel(GltfProperty.Translation, GltfInterpolation.Step, [0, 1], [3, 7]);
        AssertClose(new Vector3(3, 0, 0), Move(Vector3.Zero, 0.99, 1, false, channel));
        AssertClose(new Vector3(7, 0, 0), Move(Vector3.Zero, 1, 1, false, channel));
    }

    [Fact]
    public void CubicSplinesFollowTheirTangents()
    {
        // x = t cubed, from 0 to 2: at 0 it's 0 with a slope of 0, and at 2 it's 8 with a slope of 12
        var channel = CreateChannel(GltfProperty.Translation, GltfInterpolation.CubicSpline, [0, 2], [0, 0, 0, 12, 8, 0]);
        AssertClose(new Vector3(1, 0, 0), Move(Vector3.Zero, 1, 1, false, channel));
        AssertClose(new Vector3(3.375f, 0, 0), Move(Vector3.Zero, 1.5, 1, false, channel));
    }

    [Fact]
    public void TurnsAroundTheShortWay()
    {
        // The negative of a quaternion is the same rotation
        var channel = new GltfChannel(0, GltfProperty.Rotation, GltfInterpolation.Linear, [0, 1], [Quaternion.Identity.AsVector4(), -QuarterTurn.AsVector4()]);
        var expected = new Vector3(MathF.Cos(MathF.PI / 4), MathF.Sin(MathF.PI / 4), 0);
        AssertClose(expected, Move(Vector3.UnitX, 0.5, 1, false, channel));
    }

    [Fact]
    public void BlendingGoesPartOfTheWay()
    {
        var move = CreateChannel(GltfProperty.Translation, GltfInterpolation.Linear, [0], [8]);
        var turn = new GltfChannel(0, GltfProperty.Rotation, GltfInterpolation.Linear, [0], [QuarterTurn.AsVector4()]);
        AssertClose(new Vector3(2, 0, 0), Move(Vector3.Zero, 0, 0.25f, false, move));
        AssertClose(new Vector3(4 + MathF.Cos(MathF.PI / 4), MathF.Sin(MathF.PI / 4), 0), Move(Vector3.UnitX, 0, 0.5f, false, move, turn));
    }

    [Fact]
    public void ObjectsMoveWithTheirAnimatedParents()
    {
        // The second node is 1 to the right of the first, which turns a quarter
        var turn = new GltfChannel(0, GltfProperty.Rotation, GltfInterpolation.Linear, [0], [QuarterTurn.AsVector4()]);
        var model = CreateModel(
            [new GltfNode(-1, Rest, null), new GltfNode(0, Rest with { Translation = Vector3.UnitX }, null)],
            new GltfJoint(1, Matrix4x4.Identity),
            turn);
        var pose = new GltfPose(model);
        Assert.True(pose.TryBlend("Test", TimeSpan.Zero, 1, false));
        var joints = new GpuModelJoint[1];
        pose.GetJoints(joints);
        AssertClose(new Vector3(0, 2, 0), Transform(joints[0], Vector3.UnitX));
    }

    [Fact]
    public void MorphTargetsChangeTheShape()
    {
        // Jelly.model.cs leans by 0.25 of the height at rest, and squashes to half the height and 1.5 times the width in the Wobble animation
        var model = GltfReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Models", "Jelly.glb")));
        Assert.Empty(model.Ignored);
        var pose = new GltfPose(model);
        AssertJelly(0, 0.25f);
        Assert.True(pose.TryBlend("Wobble", TimeSpan.FromSeconds(0.5), 1, true));
        AssertJelly(1, 0.25f);
        Assert.True(pose.TryBlend("Wobble", TimeSpan.Zero, 0.5f, true));
        AssertJelly(0.5f, 0.25f);
        Assert.True(pose.TrySetMorphTarget("Lean", 1));
        AssertJelly(0.5f, 1);
        pose.Reset();
        AssertJelly(0, 0.25f);

        void AssertJelly(float squash, float lean)
        {
            var offsets = new GpuModelMorphOffset[model.MorphOffsetCount];
            pose.GetMorphOffsets(offsets);
            foreach (var part in model.Parts)
            {
                foreach (var index in model.Indices.AsSpan(part.FirstIndex, part.IndexCount))
                {
                    var vertex = model.Vertices[index];
                    var offset = offsets[part.FirstMorphVertex + vertex.MorphVertex];
                    if (part.Name != "Jelly")
                    {
                        Assert.Equal(default, offset);
                        continue;
                    }

                    // Up is Y here
                    var (x, y, z) = (vertex.Position.X, vertex.Position.Y, vertex.Position.Z);
                    AssertClose((new Vector3(x / 2, -(y + 0.5f) / 2, z / 2) * squash) + (new Vector3(y + 0.5f, 0, 0) * lean), offset.Position);
                }
            }
        }
    }

    [Fact]
    public void MorphWeightsFollowCubicSplines()
    {
        var channel = CreateChannel(GltfProperty.MorphWeight, GltfInterpolation.CubicSpline, [0, 2], [0, 0, 0, 12, 8, 0]) with { MorphTarget = 1 };
        var model = CreateModel([new GltfNode(-1, Rest, null, [0.5f, 0], [])], new GltfJoint(0, Matrix4x4.Identity), channel) with
        {
            Morphs = [new GltfMorph(0, 1, [[new(Vector3.UnitX, default)], [new(Vector3.UnitY, default)]])]
        };
        var pose = new GltfPose(model);
        Assert.True(pose.TryBlend("Test", TimeSpan.FromSeconds(1), 1, false));
        var offsets = new GpuModelMorphOffset[model.MorphOffsetCount];
        pose.GetMorphOffsets(offsets);
        Assert.Equal(default, offsets[0]);
        AssertClose(new Vector3(0.5f, 1, 0), offsets[1].Position);
    }

    private static GltfModel ReadWorm()
    {
        return GltfReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Models", "Worm.glb")));
    }

    private static GltfChannel CreateChannel(
        GltfProperty property,
        GltfInterpolation interpolation,
        float[] times,
        float[] values)
    {
        return new GltfChannel(0, property, interpolation, times, [.. values.Select(x => new Vector4(x, 0, 0, 0))]);
    }

    private static GltfModel CreateModel(
        GltfNode[] nodes,
        GltfJoint joint,
        params GltfChannel[] channels)
    {
        var duration = TimeSpan.FromSeconds(channels.Max(channel => channel.Times[^1]));
        var animation = new GpuModelAnimation("Test", duration, [.. channels]);
        return new GltfModel([], [], [], Vector3.Zero, Vector3.Zero, [], [], nodes, [.. Enumerable.Range(0, nodes.Length)], [joint], [], [animation], []);
    }

    // Where a point of an object is at a time in an animation
    private static Vector3 Move(
        Vector3 position,
        double time,
        float weight,
        bool isLooping,
        params GltfChannel[] channels)
    {
        var pose = new GltfPose(CreateModel([new GltfNode(-1, Rest, null)], new GltfJoint(0, Matrix4x4.Identity), channels));
        Assert.True(pose.TryBlend("Test", TimeSpan.FromSeconds(time), weight, isLooping));
        var joints = new GpuModelJoint[1];
        pose.GetJoints(joints);
        return Transform(joints[0], position);
    }

    private static Vector3[] GetPositions(GltfModel model, GltfPose pose)
    {
        var joints = new GpuModelJoint[model.Joints.Length];
        pose.GetJoints(joints);
        return
        [
            .. model.Vertices.Select(vertex =>
                ((Transform(joints[vertex.Joints.X], vertex.Position) * vertex.Weights.X) +
                 (Transform(joints[vertex.Joints.Y], vertex.Position) * vertex.Weights.Y) +
                 (Transform(joints[vertex.Joints.Z], vertex.Position) * vertex.Weights.Z) +
                 (Transform(joints[vertex.Joints.W], vertex.Position) * vertex.Weights.W)) / ushort.MaxValue)
        ];
    }

    private static Vector3 Transform(in GpuModelJoint joint, Vector3 position)
    {
        var column = new Vector4(position, 1);
        return new Vector3(Vector4.Dot(joint.X, column), Vector4.Dot(joint.Y, column), Vector4.Dot(joint.Z, column));
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 0.001f, $"Expected {expected}, got {actual}");
    }
}
