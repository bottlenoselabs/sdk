// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using EditorShaders = bottlenoselabs.DnaEngine.Editor;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

public sealed class EditorShaderTests
{
    [Fact]
    public void AVertexIsMovedByMorphTargetsAndThenByItsJoints()
    {
        var joints = new[]
        {
            CreateJoint(Matrix4x4.CreateScale(9)),
            CreateJoint(Matrix4x4.CreateTranslation(2, 0, 0)),
            CreateJoint(Matrix4x4.CreateTranslation(0, 4, 0))
        };
        var offsets = new EditorShaders.ModelShader.MorphOffset[] { new(new Vector3(9), new Vector3(9)), new(new Vector3(0, 0, 1), Vector3.Zero) };
        var texture = new Texture2D(1, 1, [Vector4.One]);
        var shader = new EditorShaders.ModelShader(
            new EditorShaders.ModelVertexUniforms(Matrix4x4.CreateScale(2), Matrix4x4.Identity, 1, 1),
            default,
            new StorageBuffer<EditorShaders.Joint>(joints),
            new StorageBuffer<EditorShaders.ModelShader.MorphOffset>(offsets),
            texture,
            texture,
            texture,
            texture,
            texture);

        var output = shader.VertexMain(new EditorShaders.ModelShader.Vertex(
            Vector3.UnitX,
            Vector3.UnitY,
            Vector2.Zero,
            Vector4.One,
            new UInt4(0, 1, 0, 0),
            new Vector4(0.25f, 0.75f, 0, 0),
            0));

        Assert.Equal(new Vector3(1.5f, 3, 1), output.WorldPosition);
        Assert.Equal(new Vector4(3, 6, 2, 1), output.Position);
        Assert.Equal(Vector3.UnitY, output.Normal);
    }

    [Fact]
    public void ASurfaceThatFacesAwayFromTheSunOnlyHasLightFromAround()
    {
        var surface = EditorShaders.LitSurface.Create(-Vector3.UnitY, Vector3.One, 0, 0.5f);
        Assert.Equal(Vector3.Zero, surface.GetSunLight(-Vector3.UnitY));
        Assert.True(Vector3.GreaterThanAll(surface.GetSurroundingLight(-Vector3.UnitY), Vector3.Zero));
    }

    private static EditorShaders.Joint CreateJoint(Matrix4x4 matrix)
    {
        var columns = Matrix4x4.Transpose(matrix);
        return new EditorShaders.Joint(columns.X, columns.Y, columns.Z);
    }
}
