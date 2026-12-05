// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Shows the result of a matrix operation in each of its columns. MatrixTests compares them with System.Numerics on the CPU
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../MatrixUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal sealed class MatricesShader([VertexUniforms] MatrixUniforms vertexUniforms, [FragmentUniforms] MatrixUniforms uniforms) : Shader
{
    public const int ColumnCount = 20;

    private static readonly Matrix4x4 Constant = new(
        0.1f, 0.2f, 0.3f, 0.4f,
        -0.5f, 0.6f, -0.7f, 0.8f,
        0.9f, -0.8f, 0.7f, 0.6f,
        0.5f, 0.4f, -0.3f, 0.2f);

    // A triangle that covers the whole window
    public Varyings VertexMain([VertexId] uint id)
    {
        var texCoord = Vector2.Zero;
        if (id == 1)
        {
            texCoord.X = 2;
        }
        else if (id == 2)
        {
            texCoord.Y = 2;
        }

        var topLeft = new Vector2(-1, 1);
        var bottomRight = new Vector2(1, -1);
        var position = topLeft + (texCoord * (bottomRight - topLeft));

        Varyings output;
        output.TexCoord = texCoord;
        output.FromVertexStage = Vector4.Transform(vertexUniforms.Vector, vertexUniforms.First * vertexUniforms.Second);
        output.Position = new Vector4(position, 0, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var column = (int)(input.TexCoord.X * ColumnCount);
        var result = GetResult(column, input.FromVertexStage);
        var color = (result.XYZ * 0.5f) + new Vector3(0.5f);
        return new Vector4(color, 1);
    }

    public Vector4 GetResult(int column, Vector4 fromVertexStage)
    {
        var first = uniforms.First;
        var second = uniforms.Second;
        var vector = uniforms.Vector;
        var changed = first;

        if (column == 0)
        {
            return fromVertexStage;
        }

        if (column == 1)
        {
            return Vector4.Transform(vector, first);
        }

        if (column == 2)
        {
            return Vector4.Transform(vector.XYZ, first);
        }

        if (column == 3)
        {
            return Vector4.Transform(vector.XY, first);
        }

        if (column == 4)
        {
            return new Vector4(Vector3.Transform(vector.XYZ, first), 0);
        }

        if (column == 5)
        {
            return new Vector4(Vector3.TransformNormal(vector.XYZ, first), 0);
        }

        if (column == 6)
        {
            return new Vector4(Vector2.Transform(vector.XY, first), 0, 0);
        }

        if (column == 7)
        {
            return new Vector4(Vector2.TransformNormal(vector.XY, first), 0, 0);
        }

        if (column == 8)
        {
            return Vector4.Transform(vector, Matrix4x4.Transpose(first));
        }

        if (column == 9)
        {
            return Vector4.Transform(vector, Matrix4x4.Multiply(second, first));
        }

        if (column == 10)
        {
            var mixed = (first + second) - (first * 0.5f);
            return Vector4.Transform(vector, mixed);
        }

        if (column == 11)
        {
            return new Vector4(first.M12, first.M31, first.M43, 0);
        }

        if (column == 12)
        {
            return new Vector4(first[0, 2], first[2].Y, first.GetElement(3, 1), 0);
        }

        if (column == 13)
        {
            return first.Y + second.GetRow(2);
        }

        if (column == 14)
        {
            return new Vector4(first.Translation, 0);
        }

        if (column == 15)
        {
            return Vector4.Transform(vector, Constant) * 0.5f;
        }

        if (column == 16)
        {
            var determinants = new Vector2(first.GetDeterminant(), second.GetDeterminant());
            return new Vector4(determinants * 20, 0, 0);
        }

        if (column == 17)
        {
            changed *= second;
            return Vector4.Transform(vector, changed);
        }

        if (column == 18)
        {
            changed.Translation = vector.XYZ;
            changed.M12 = 0.5f;
            changed[1] = second.X;
            return Vector4.Transform(vector, changed) * 0.5f;
        }

        return Vector4.Transform(vector, -Matrix4x4.Identity);
    }

    internal struct Varyings
    {
        public Vector2 TexCoord;

        public Vector4 FromVertexStage;

        [Position]
        public Vector4 Position;
    }
}
