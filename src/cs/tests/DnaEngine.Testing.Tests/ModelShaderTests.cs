// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.Models3D.Gltf;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class ModelShaderTests
{
    private static readonly Matrix4x4 Stretched =
        Matrix4x4.CreateScale(1, 3, 0.5f) * Matrix4x4.CreateFromYawPitchRoll(0.4f, 0.7f, -0.3f) * Matrix4x4.CreateTranslation(1, 2, 3);

    [Fact]
    public void AJointMovesPositionsAsItsMatrix()
    {
        var position = new Vector3(0.3f, -0.6f, 0.9f);
        AssertClose(Vector3.Transform(position, Stretched), CreateJoint(Stretched).TransformPosition(position));
    }

    [Fact]
    public void NormalsStayAtRightAnglesToAStretchedSurface()
    {
        var right = new Vector3(1, 2, 0.5f);
        var down = new Vector3(-0.3f, 1, 2);
        var normal = CreateJoint(Stretched).TransformNormal(Vector3.Cross(right, down));

        var expected = Vector3.Cross(Vector3.TransformNormal(right, Stretched), Vector3.TransformNormal(down, Stretched));
        AssertClose(Vector3.Normalize(expected), Vector3.Normalize(normal));
    }

    [Fact]
    public void AVertexIsMovedByMorphTargetsAndThenByItsJoints()
    {
        var joints = new[] { Stretched, Matrix4x4.CreateTranslation(2, 0, 0), Matrix4x4.CreateTranslation(0, 4, 0) }.Select(CreateJoint).ToArray();
        var offsets = new ModelShader.MorphOffset[] { new(new Vector3(9), new Vector3(9)), new(new Vector3(0, 0, 1), Vector3.Zero) };
        var texture = new Texture2D(1, 1, [Vector4.One]);
        var shader = new ModelShader(
            new ModelVertexUniforms(Matrix4x4.CreateScale(2), Matrix4x4.Identity, Matrix4x4.Identity, 1, 1),
            default,
            new StorageBuffer<Joint>(joints),
            new StorageBuffer<ModelShader.MorphOffset>(offsets),
            texture,
            texture,
            texture,
            texture,
            texture);

        var output = shader.VertexMain(new ModelShader.Vertex(
            Vector3.UnitX,
            Vector3.UnitY,
            Vector2.Zero,
            Vector4.One,
            new UInt4(0, 1, 0, 0),
            new Vector4(0.25f, 0.75f, 0, 0),
            0));

        AssertClose(new Vector3(1.5f, 3, 1), output.WorldPosition);
        AssertClose(new Vector3(3, 6, 2), output.Position.XYZ);
        AssertClose(Vector3.UnitY, output.Normal);
    }

    [Fact]
    public void TheWorldMatrixPlacesTheModelAndTurnsItsNormals()
    {
        var joints = new[] { CreateJoint(Matrix4x4.Identity) };
        var offsets = new ModelShader.MorphOffset[] { new(Vector3.Zero, Vector3.Zero) };
        var texture = new Texture2D(1, 1, [Vector4.One]);
        var world = Matrix4x4.CreateScale(1, 4, 1) * Matrix4x4.CreateRotationZ(MathF.PI / 2) * Matrix4x4.CreateTranslation(10, 0, 0);
        _ = Matrix4x4.Invert(world, out var inverse);
        var shader = new ModelShader(
            new ModelVertexUniforms(world, world, Matrix4x4.Transpose(inverse), 0, 0),
            default,
            new StorageBuffer<Joint>(joints),
            new StorageBuffer<ModelShader.MorphOffset>(offsets),
            texture,
            texture,
            texture,
            texture,
            texture);

        var surfaceNormal = Vector3.Normalize(new Vector3(1, 1, 0));
        var output = shader.VertexMain(new ModelShader.Vertex(
            Vector3.UnitY,
            surfaceNormal,
            Vector2.Zero,
            Vector4.One,
            default,
            new Vector4(1, 0, 0, 0),
            0));

        AssertClose(new Vector3(6, 0, 0), output.WorldPosition);
        var alongSurface = Vector3.TransformNormal(new Vector3(1, -1, 0), world);
        Assert.Equal(0, Vector3.Dot(alongSurface, output.Normal), 0.0001f);
    }

    [Fact]
    public void MetalsOnlyMirrorInTheirOwnColor()
    {
        var gold = new Vector3(1, 0.8f, 0.3f);
        var metal = LitSurface.Create(Vector3.UnitY, gold, 1, 0.5f);
        Assert.Equal(Vector3.Zero, metal.ScatteredColor);
        AssertClose(gold, metal.MirroredColor);

        var plastic = LitSurface.Create(Vector3.UnitY, gold, 0, 0.5f);
        Assert.Equal(gold, plastic.ScatteredColor);
        AssertClose(new Vector3(0.04f), plastic.MirroredColor);
    }

    [Fact]
    public void ASurfaceThatFacesAwayFromTheSunOnlyHasLightFromAround()
    {
        var surface = LitSurface.Create(-Vector3.UnitY, Vector3.One, 0, 0.5f);
        Assert.Equal(Vector3.Zero, surface.GetSunLight(-Vector3.UnitY));
        Assert.True(Vector3.GreaterThanAll(surface.GetSurroundingLight(-Vector3.UnitY), Vector3.Zero));
    }

    private static Joint CreateJoint(Matrix4x4 matrix)
    {
        var columns = Matrix4x4.Transpose(matrix);
        return new Joint(columns.X, columns.Y, columns.Z);
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.True((expected - actual).Length() < 0.0001f, $"{actual} instead of {expected}");
    }
}
