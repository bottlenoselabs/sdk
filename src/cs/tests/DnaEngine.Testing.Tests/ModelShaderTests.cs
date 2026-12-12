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

    private static readonly Vector3 Sky = new(0.2f, 0.4f, 0.8f);
    private static readonly Vector3 Ground = new(0.3f, 0.2f, 0.1f);
    private static readonly Vector3 Warm = new(1, 0.5f, 0.25f);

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
            default,
            new StorageBuffer<Joint>(joints),
            new StorageBuffer<ModelShader.MorphOffset>(offsets),
            new StorageBuffer<ModelLight>([]),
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
            default,
            new StorageBuffer<Joint>(joints),
            new StorageBuffer<ModelShader.MorphOffset>(offsets),
            new StorageBuffer<ModelLight>([]),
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
    public void ASurfaceThatFacesAwayFromALightOnlyHasLightFromAround()
    {
        var surface = LitSurface.Create(-Vector3.UnitY, Vector3.One, 0, 0.5f);
        var light = new ArrivingLight(Vector3.Normalize(new Vector3(0.5f, 0.8f, 0.6f)), Vector3.One);
        Assert.Equal(Vector3.Zero, surface.GetLight(light, -Vector3.UnitY));
        Assert.True(Vector3.GreaterThanAll(surface.GetSurroundingLight(-Vector3.UnitY, Sky, Ground), Vector3.Zero));
    }

    [Fact]
    public void LightFromAroundIsTheSkyAboveAndTheGroundBelow()
    {
        var mirroredPart = new Vector3(0.04f);
        var up = LitSurface.Create(Vector3.UnitY, Vector3.One, 0, 1);
        AssertClose(Sky * (Vector3.One + mirroredPart), up.GetSurroundingLight(Vector3.UnitY, Sky, Ground));

        var down = LitSurface.Create(-Vector3.UnitY, Vector3.One, 0, 1);
        AssertClose(Ground * (Vector3.One + mirroredPart), down.GetSurroundingLight(-Vector3.UnitY, Sky, Ground));

        var sideways = LitSurface.Create(Vector3.UnitX, Vector3.One, 0, 1);
        AssertClose((Sky + Ground) / 2 * (Vector3.One + mirroredPart), sideways.GetSurroundingLight(Vector3.UnitX, Sky, Ground));
    }

    [Fact]
    public void ADirectionalLightIsTheSameEverywhere()
    {
        var light = new ModelLight(Warm, ModelLight.Directional, default, 0, -Vector3.UnitY, 0, 0);
        foreach (var position in new[] { Vector3.Zero, new Vector3(100, -50, 3) })
        {
            var arriving = ArrivingLight.Create(light, position);
            Assert.Equal(Warm, arriving.Color);
            Assert.Equal(Vector3.UnitY, arriving.DirectionToLight);
        }
    }

    [Fact]
    public void APointLightFadesWithTheSquareOfTheDistanceAndEndsAtItsRange()
    {
        var light = new ModelLight(Warm, ModelLight.Point, new Vector3(0, 10, 0), 100, default, 0, 0);
        var oneAway = ArrivingLight.Create(light, new Vector3(0, 9, 0));
        Assert.Equal(Vector3.UnitY, oneAway.DirectionToLight);
        AssertClose(Warm, oneAway.Color);

        var twoAway = ArrivingLight.Create(light, new Vector3(2, 10, 0));
        AssertClose(-Vector3.UnitX, twoAway.DirectionToLight);
        AssertClose(Warm / 4, twoAway.Color);

        var beforeRange = ArrivingLight.Create(light, new Vector3(0, 10, 90));
        Assert.InRange(beforeRange.Color.X, 0.000001f, Warm.X / (90 * 90) / 2);
        Assert.Equal(Vector3.Zero, ArrivingLight.Create(light, new Vector3(0, 10, 100)).Color);
        Assert.Equal(Vector3.Zero, ArrivingLight.Create(light, new Vector3(0, 10, 250)).Color);
    }

    [Fact]
    public void ALightIsNotBrighterAtItsOwnPositionThanNextToIt()
    {
        var light = new ModelLight(Warm, ModelLight.Point, Vector3.Zero, 100, default, 0, 0);
        var atLight = ArrivingLight.Create(light, Vector3.Zero).Color;
        Assert.True(float.IsFinite(atLight.X));
        AssertClose(ArrivingLight.Create(light, new Vector3(0.01f, 0, 0)).Color, atLight);
    }

    [Fact]
    public void ASpotLightOnlyLightsWhatIsInItsCone()
    {
        const float innerAngle = 0.2f;
        const float outerAngle = 0.4f;
        var coneScale = 1 / (MathF.Cos(innerAngle) - MathF.Cos(outerAngle));
        var coneOffset = -MathF.Cos(outerAngle) * coneScale;
        var light = new ModelLight(Warm, ModelLight.Spot, Vector3.Zero, 100, -Vector3.UnitY, coneScale, coneOffset);

        AssertClose(Warm, ArrivingLight.Create(light, GetPositionBelow(0)).Color);
        AssertClose(Warm, ArrivingLight.Create(light, GetPositionBelow(innerAngle - 0.01f)).Color);
        Assert.InRange(ArrivingLight.Create(light, GetPositionBelow(0.3f)).Color.X, 0.05f, Warm.X - 0.05f);
        Assert.Equal(Vector3.Zero, ArrivingLight.Create(light, GetPositionBelow(outerAngle + 0.01f)).Color);
        Assert.Equal(Vector3.Zero, ArrivingLight.Create(light, Vector3.UnitY).Color);

        static Vector3 GetPositionBelow(float angle)
        {
            return new Vector3(MathF.Sin(angle), -MathF.Cos(angle), 0);
        }
    }

    [Fact]
    public void EveryLightAddsItsLight()
    {
        var lights = new ModelLight[]
        {
            new(Warm, ModelLight.Directional, default, 0, -Vector3.UnitY, 0, 0),
            new(Vector3.One, ModelLight.Point, new Vector3(0, 2, 0), 100, default, 0, 0),
            new(new Vector3(9), ModelLight.Point, new Vector3(0, 1, 0), 100, default, 0, 0)
        };
        var surface = LitSurface.Create(Vector3.UnitY, Vector3.One, 0, 1);
        var directionToCamera = Vector3.Normalize(new Vector3(1, 1, 0));
        var first = surface.GetLight(ArrivingLight.Create(lights[0], Vector3.Zero), directionToCamera);
        var second = surface.GetLight(ArrivingLight.Create(lights[1], Vector3.Zero), directionToCamera);
        Assert.True(Vector3.GreaterThanAll(first, Vector3.Zero) && Vector3.GreaterThanAll(second, Vector3.Zero));

        Assert.Equal(Vector3.Zero, CreateShader(lights, 0).GetDirectLight(surface, Vector3.Zero, directionToCamera));
        AssertClose(first, CreateShader(lights, 1).GetDirectLight(surface, Vector3.Zero, directionToCamera));
        AssertClose(first + second, CreateShader(lights, 2).GetDirectLight(surface, Vector3.Zero, directionToCamera));
    }

    private static ModelShader CreateShader(ModelLight[] lights, uint lightCount)
    {
        var texture = new Texture2D(1, 1, [Vector4.One]);
        return new ModelShader(
            default,
            default,
            new ModelLightingUniforms(Sky, lightCount, Ground),
            new StorageBuffer<Joint>([]),
            new StorageBuffer<ModelShader.MorphOffset>([]),
            new StorageBuffer<ModelLight>(lights),
            texture,
            texture,
            texture,
            texture,
            texture);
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
