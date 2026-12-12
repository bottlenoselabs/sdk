// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../StorageItem.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal sealed class FragmentStorageShader(
    StorageBuffer<Vector3> tints,
    StorageBuffer<StorageItem> items,
    StorageBuffer<Vector3> colors) : Shader
{
    public const int ItemCount = 4;
    public const int ValueCount = 4;
    public const int ColumnCount = ItemCount * ValueCount;
    public const int VerticesPerColumn = 6;
    public const int TintCount = 8;

    public Varyings VertexMain([VertexId] uint id)
    {
        var column = id / VerticesPerColumn;
        var corner = GetCorner(id % VerticesPerColumn);
        var bottomLeft = new Vector2(-1, -1);
        var columnSize = new Vector2(2f / ColumnCount, 2);
        var columnCorner = corner + new Vector2(column, 0);
        var position = bottomLeft + (columnCorner * columnSize);

        Varyings output;
        output.Tint = tints[column % TintCount];
        output.Column = column;
        output.Position = new Vector4(position, 0, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var column = (uint)(input.Column + 0.5f);
        var value = GetValue(column / ValueCount, column % ValueCount);
        var color = Lerp(value, input.Tint, 0.25f);
        return new Vector4(color, 1);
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

    private Vector3 GetValue(uint itemIndex, uint value)
    {
        var item = items[itemIndex];
        if (value == 0)
        {
            return item.Color * item.Scale;
        }

        if (value == 1)
        {
            return item.Details.Tint;
        }

        if (value == 2)
        {
            return Vector4.Transform(item.Vector, item.Transform).XYZ;
        }

        return GetColor(colors, item.Details.Index);
    }

    internal struct Varyings
    {
        public Vector3 Tint;

        public float Column;

        [Position]
        public Vector4 Position;
    }
}
