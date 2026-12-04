// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Shows in each column what only the fragment stage can do, or whole numbers of the vertices. FragmentTests has what they should be
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class FragmentsShader : Shader
{
    public const int ColumnCount = 8;

    public Varyings VertexMain(Vertex vertex)
    {
        var topLeft = new Vector2(-1, 1);
        var bottomRight = new Vector2(1, -1);
        var position = topLeft + (vertex.TexCoord * (bottomRight - topLeft));

        Varyings output;
        output.TexCoord = vertex.TexCoord;
        output.Values = vertex.Values;
        output.Column = vertex.Column;
        output.Position = new Vector4(position, 0, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var color = GetColor(input);
        return new Vector4(color, 1);
    }

    // Whole numbers are the same in all of a triangle's pixels
    private static Vector3 GetValues(UInt4 values)
    {
        return new Vector3(values.X, values.Y, values.Z) / new Vector3(200, 65535, 65535);
    }

    private static float GetSum(UInt4 values)
    {
        var sum = 0u;
        for (var i = 0; i < 4; i++)
        {
            sum += values[i];
        }

        return sum / 100000f;
    }

    private static void DiscardOutside(float distance)
    {
        if (distance > 0.25f)
        {
            Discard();
        }
    }

    private static Vector3 GetColor(Varyings input)
    {
        // How much these change is the same everywhere
        var scaled = input.TexCoord * new Vector2(100, 20);
        if (input.Column == 0)
        {
            return GetValues(input.Values);
        }

        if (input.Column == 1)
        {
            return new Vector3(GetSum(input.Values));
        }

        if (input.Column == 2)
        {
            var right = Ddx(scaled.X);
            var down = Ddy(scaled.Y);
            return new Vector3(right, down, 0);
        }

        if (input.Column == 3)
        {
            var change = Ddx(scaled) + Ddy(scaled);
            return new Vector3(change, 0);
        }

        if (input.Column == 4)
        {
            var value = new Vector3(scaled, scaled.X + scaled.Y);
            return Ddy(value);
        }

        if (input.Column == 5)
        {
            var value = new Vector4(scaled.Y, scaled.X * 2, scaled.X, 1);
            return Ddx(value).XYZ;
        }

        if (input.Column == 6)
        {
            DiscardOutside(Abs(input.TexCoord.Y - 0.5f));
        }

        return Vector3.One;
    }

    internal record struct Vertex(
        Vector2 TexCoord,
        UInt4 Values,
        uint Column);

    internal struct Varyings
    {
        public Vector2 TexCoord;

        public UInt4 Values;

        public uint Column;

        [Position]
        public Vector4 Position;
    }
}
