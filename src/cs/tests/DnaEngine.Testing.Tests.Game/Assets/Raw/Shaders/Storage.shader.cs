// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Shows what it reads from storage buffers, each in a column. StorageTests compares them with the CPU
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../StorageItem.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;

// The unused one is here to test that those after it still have the right slots
#pragma warning disable CS9113
internal sealed class StorageShader(
    StorageBuffer<StorageItem> items,
    StorageBuffer<StorageItem> unused,
    StorageBuffer<Vector3> colors) : Shader
#pragma warning restore CS9113
{
    public const int ItemCount = 4;
    public const int ValueCount = 7;
    public const int ColumnCount = ItemCount * ValueCount;
    public const int VerticesPerColumn = 6;

    // Two triangles for each column, from the top to the bottom of the window
    public Varyings VertexMain([VertexId] uint id)
    {
        var column = (int)(id / VerticesPerColumn);
        var corner = GetCorner(id % VerticesPerColumn);
        // The window goes from -1, -1 at the bottom left to 1, 1
        var bottomLeft = new Vector2(-1, -1);
        var columnSize = new Vector2(2f / ColumnCount, 2);
        var columnCorner = corner + new Vector2(column, 0);
        var position = bottomLeft + (columnCorner * columnSize);

        Varyings output;
        output.Color = GetValue(column / ValueCount, column % ValueCount);
        output.Position = new Vector4(position, 0, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        return new Vector4(input.Color, 1);
    }

    private static Vector2 GetCorner(uint index)
    {
        if (index == 1)
        {
            return Vector2.UnitX;
        }

        if (index == 2 || index == 4)
        {
            return Vector2.One;
        }

        return index == 5 ? Vector2.UnitY : Vector2.Zero;
    }

    private static Vector3 GetColor(StorageBuffer<Vector3> buffer, uint index)
    {
        return buffer[index];
    }

    private Vector3 GetValue(int itemIndex, int value)
    {
        var item = items[itemIndex];
        var details = item.Details;
        if (value == 0)
        {
            return item.Color * item.Scale;
        }

        if (value == 1)
        {
            return new Vector3(details.Offset, details.Index * 0.1f);
        }

        if (value == 2)
        {
            return new Vector3(details.Signed * -0.2f);
        }

        if (value == 3)
        {
            return items[itemIndex].Details.Tint;
        }

        if (value == 4)
        {
            return Vector4.Transform(item.Vector, item.Transform).XYZ;
        }

        if (value == 5)
        {
            return item.Vector.XYZ;
        }

        return GetColor(colors, details.Index);
    }

    internal struct Varyings
    {
        public Vector3 Color;

        [Position]
        public Vector4 Position;
    }
}
