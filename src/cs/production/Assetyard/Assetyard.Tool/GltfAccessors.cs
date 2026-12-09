// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Text.Json.Nodes;

namespace bottlenoselabs.Assetyard;

internal static class GltfAccessors
{
    public const int Byte = 5120;

    public const int UnsignedByte = 5121;

    public const int Short = 5122;

    public const int UnsignedShort = 5123;

    public const int UnsignedInt = 5125;

    public const int Float = 5126;

    public static int GetComponentSize(int componentType)
    {
        return componentType switch
        {
            Byte or UnsignedByte => 1,
            Short or UnsignedShort => 2,
            UnsignedInt or Float => 4,
            _ => throw new FormatException($"an accessor's component type, {componentType}, isn't one of glTF's")
        };
    }

    public static int GetComponentCount(string type)
    {
        return type switch
        {
            "SCALAR" => 1,
            "VEC2" => 2,
            "VEC3" => 3,
            "VEC4" => 4,
            "MAT2" => 4,
            "MAT3" => 9,
            "MAT4" => 16,
            _ => throw new FormatException($"an accessor's type, {type}, isn't one of glTF's")
        };
    }

    public static int GetElementSize(int componentType, string type)
    {
        var componentSize = GetComponentSize(componentType);
        var (columns, rows) = type switch
        {
            "MAT2" => (2, 2),
            "MAT3" => (3, 3),
            "MAT4" => (4, 4),
            _ => (1, GetComponentCount(type))
        };

        var columnSize = rows * componentSize;
        return columns * (columns > 1 ? Glb.PadToFour(columnSize) : columnSize);
    }

    public static byte[] Read(
        JsonNode accessor,
        JsonArray bufferViews,
        byte[] binary)
    {
        var count = GetCount(accessor);
        var elementSize = GetElementSize(GetComponentType(accessor), GetAccessorType(accessor));
        var elements = new byte[checked(count * elementSize)];
        if (accessor["bufferView"]?.GetValue<int>() is { } viewIndex)
        {
            var view = GetView(bufferViews, viewIndex);
            var stride = view["byteStride"]?.GetValue<int>() ?? elementSize;
            var offset = accessor["byteOffset"]?.GetValue<int>() ?? 0;
            var bytes = Glb.GetBytes(binary, view);
            if (stride < elementSize || offset < 0 || (long)offset + ((long)(count - 1) * stride) + elementSize > bytes.Length)
            {
                throw new FormatException("an accessor isn't inside its buffer view");
            }

            for (var i = 0; i < count; i++)
            {
                bytes.Slice(offset + (i * stride), elementSize).CopyTo(elements.AsSpan(i * elementSize));
            }
        }

        if (accessor["sparse"] is { } sparse)
        {
            ReadSparse(sparse, bufferViews, binary, elements, elementSize);
        }

        return elements;
    }

    public static float[] ToFloats(
        ReadOnlySpan<byte> elements,
        int componentType,
        bool isNormalized)
    {
        if (componentType != Float && !isNormalized)
        {
            throw new FormatException("an accessor's components aren't floats or normalized");
        }

        var componentSize = GetComponentSize(componentType);
        var numbers = new float[elements.Length / componentSize];
        for (var i = 0; i < numbers.Length; i++)
        {
            var component = elements[(i * componentSize)..];
            numbers[i] = componentType switch
            {
                Float => BinaryPrimitives.ReadSingleLittleEndian(component),
                Byte => Math.Max((sbyte)component[0] / 127f, -1f),
                UnsignedByte => component[0] / 255f,
                Short => Math.Max(BinaryPrimitives.ReadInt16LittleEndian(component) / 32767f, -1f),
                UnsignedShort => BinaryPrimitives.ReadUInt16LittleEndian(component) / 65535f,
                _ => throw new FormatException("an accessor's components aren't floats or normalized")
            };
        }

        return numbers;
    }

    public static uint[] ToIndices(ReadOnlySpan<byte> elements, int componentType)
    {
        var size = GetComponentSize(componentType);
        var indices = new uint[elements.Length / size];
        for (var i = 0; i < indices.Length; i++)
        {
            var index = elements[(i * size)..];
            indices[i] = componentType switch
            {
                UnsignedByte => index[0],
                UnsignedShort => BinaryPrimitives.ReadUInt16LittleEndian(index),
                UnsignedInt => BinaryPrimitives.ReadUInt32LittleEndian(index),
                _ => throw new FormatException("indices aren't unsigned integers")
            };
        }

        return indices;
    }

    public static int GetCount(JsonNode accessor)
    {
        var count = accessor["count"]?.GetValue<int>() ?? 0;
        return count > 0 ? count : throw new FormatException("an accessor has no elements");
    }

    public static int GetComponentType(JsonNode accessor)
    {
        return accessor["componentType"]?.GetValue<int>() ?? throw new FormatException("an accessor has no component type");
    }

    public static string GetAccessorType(JsonNode accessor)
    {
        return accessor["type"]?.GetValue<string>() ?? throw new FormatException("an accessor has no type");
    }

    public static bool IsNormalized(JsonNode accessor)
    {
        return accessor["normalized"]?.GetValue<bool>() ?? false;
    }

    private static void ReadSparse(
        JsonNode sparse,
        JsonArray bufferViews,
        byte[] binary,
        byte[] elements,
        int elementSize)
    {
        var count = sparse["count"]?.GetValue<int>() ?? 0;
        var indexNode = sparse["indices"] ?? throw new FormatException("a sparse accessor has no indices");
        var valueNode = sparse["values"] ?? throw new FormatException("a sparse accessor has no values");
        var indexType = indexNode["componentType"]?.GetValue<int>() ?? throw new FormatException("sparse indices have no component type");
        var indexSize = GetComponentSize(indexType);
        var indexBytes = GetSparseBytes(indexNode, bufferViews, binary, count * indexSize);
        var valueBytes = GetSparseBytes(valueNode, bufferViews, binary, count * elementSize);
        var indices = ToIndices(indexBytes, indexType);
        for (var i = 0; i < count; i++)
        {
            if (indices[i] >= elements.Length / elementSize)
            {
                throw new FormatException("a sparse accessor's index is past its end");
            }

            valueBytes.Slice(i * elementSize, elementSize).CopyTo(elements.AsSpan((int)indices[i] * elementSize));
        }
    }

    private static ReadOnlySpan<byte> GetSparseBytes(
        JsonNode node,
        JsonArray bufferViews,
        byte[] binary,
        int length)
    {
        var view = GetView(bufferViews, node["bufferView"]?.GetValue<int>() ?? -1);
        var offset = node["byteOffset"]?.GetValue<int>() ?? 0;
        var bytes = Glb.GetBytes(binary, view);
        return offset >= 0 && length >= 0 && offset <= bytes.Length - length
            ? bytes.Slice(offset, length)
            : throw new FormatException("a sparse accessor isn't inside its buffer view");
    }

    private static JsonNode GetView(JsonArray bufferViews, int index)
    {
        return index >= 0 && index < bufferViews.Count && bufferViews[index] is { } view
            ? view
            : throw new FormatException($"there's no buffer view {index}");
    }
}
