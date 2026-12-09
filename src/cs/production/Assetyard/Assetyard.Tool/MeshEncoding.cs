// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;

namespace bottlenoselabs.Assetyard;

internal static class MeshEncoding
{
    public const string AttributesMode = "ATTRIBUTES";

    public const string TrianglesMode = "TRIANGLES";

    public const string IndicesMode = "INDICES";

    public const string NoFilter = "NONE";

    public const int VertexTarget = 34962;

    public const int IndexTarget = 34963;

    public const int PositionBits = 17;

    public const int NormalBits = 12;

    public const int TextureCoordinateBits = 17;

    public const int NormalDeltaBits = 13;

    public const int RotationBits = 16;

    public const int VectorBits = 20;

    private const string ExponentialFilter = "EXPONENTIAL";
    private const string OctahedralFilter = "OCTAHEDRAL";
    private const string QuaternionFilter = "QUATERNION";

    private const int FilterStride = 8;

    public static EncodedAccessor EncodeUnchanged(
        byte[] elements,
        int count,
        int componentType,
        string type,
        bool isNormalized,
        bool isVertex,
        bool keepsBounds)
    {
        var elementSize = GltfAccessors.GetElementSize(componentType, type);
        var stride = isVertex ? Glb.PadToFour(elementSize) : elementSize;
        var data = stride == elementSize ? elements : Pad(elements, count, elementSize, stride);
        var isCompressible = stride % 4 == 0 && stride <= 256;
        return new EncodedAccessor
        {
            ComponentType = componentType,
            Type = type,
            IsNormalized = isNormalized,
            Count = count,
            Stride = stride,
            Compressed = isCompressible ? MeshOptimizer.EncodeVertices(data, count, stride) : null,
            Elements = isCompressible ? null : data,
            Target = isVertex ? VertexTarget : null,
            KeepsBounds = keepsBounds
        };
    }

    public static EncodedAccessor EncodeExponential(
        float[] numbers,
        int count,
        string type,
        int bits,
        MeshOptimizer.ExponentMode mode,
        bool isVertex,
        bool hasBounds)
    {
        var components = GltfAccessors.GetComponentCount(type);
        var stride = components * sizeof(float);
        var filtered = new byte[numbers.Length * sizeof(float)];
        MeshOptimizer.EncodeExponentialFilter(filtered, stride, bits, numbers, mode);

        float[]? minimum = null;
        float[]? maximum = null;
        if (hasBounds)
        {
            var decoded = filtered.ToArray();
            MeshOptimizer.DecodeExponentialFilter(decoded, stride);
            (minimum, maximum) = GetBounds(GltfAccessors.ToFloats(decoded, GltfAccessors.Float, isNormalized: false), components);
        }

        return new EncodedAccessor
        {
            ComponentType = GltfAccessors.Float,
            Type = type,
            Count = count,
            Stride = stride,
            Compressed = MeshOptimizer.EncodeVertices(filtered, count, stride),
            Filter = ExponentialFilter,
            Target = isVertex ? VertexTarget : null,
            Minimum = minimum,
            Maximum = maximum
        };
    }

    public static EncodedAccessor EncodeOctahedral(
        float[] vectors,
        int count,
        string type)
    {
        var filtered = new byte[count * FilterStride];
        MeshOptimizer.EncodeOctahedralFilter(filtered, FilterStride, NormalBits, vectors);
        return new EncodedAccessor
        {
            ComponentType = GltfAccessors.Short,
            Type = type,
            IsNormalized = true,
            Count = count,
            Stride = FilterStride,
            Compressed = MeshOptimizer.EncodeVertices(filtered, count, FilterStride),
            Filter = OctahedralFilter,
            Target = VertexTarget
        };
    }

    public static EncodedAccessor EncodeQuaternions(float[] quaternions, int count)
    {
        var filtered = new byte[count * FilterStride];
        MeshOptimizer.EncodeQuaternionFilter(filtered, RotationBits, quaternions);
        return new EncodedAccessor
        {
            ComponentType = GltfAccessors.Short,
            Type = "VEC4",
            IsNormalized = true,
            Count = count,
            Stride = FilterStride,
            Compressed = MeshOptimizer.EncodeVertices(filtered, count, FilterStride),
            Filter = QuaternionFilter
        };
    }

    public static EncodedAccessor EncodeColors(float[] colors, int count)
    {
        var elements = new byte[count * FilterStride];
        for (var i = 0; i < colors.Length; i++)
        {
            var value = (ushort)MathF.Round(colors[i] * ushort.MaxValue);
            BinaryPrimitives.WriteUInt16LittleEndian(elements.AsSpan(i * sizeof(ushort)), value);
        }

        return new EncodedAccessor
        {
            ComponentType = GltfAccessors.UnsignedShort,
            Type = "VEC4",
            IsNormalized = true,
            Count = count,
            Stride = FilterStride,
            Compressed = MeshOptimizer.EncodeVertices(elements, count, FilterStride),
            Target = VertexTarget
        };
    }

    public static EncodedAccessor EncodeTriangles(uint[] indices, int vertexCount)
    {
        var isShort = vertexCount <= ushort.MaxValue;
        return new EncodedAccessor
        {
            ComponentType = isShort ? GltfAccessors.UnsignedShort : GltfAccessors.UnsignedInt,
            Type = "SCALAR",
            Count = indices.Length,
            Stride = isShort ? sizeof(ushort) : sizeof(uint),
            Compressed = MeshOptimizer.EncodeIndices(indices, vertexCount),
            Mode = TrianglesMode,
            Target = IndexTarget,
            KeepsBounds = true
        };
    }

    public static EncodedAccessor EncodeIndexSequence(uint[] indices, int vertexCount)
    {
        var isShort = vertexCount <= ushort.MaxValue;
        return new EncodedAccessor
        {
            ComponentType = isShort ? GltfAccessors.UnsignedShort : GltfAccessors.UnsignedInt,
            Type = "SCALAR",
            Count = indices.Length,
            Stride = isShort ? sizeof(ushort) : sizeof(uint),
            Compressed = MeshOptimizer.EncodeIndexSequence(indices, vertexCount),
            Mode = IndicesMode,
            Target = IndexTarget,
            KeepsBounds = true
        };
    }

    public static (float[] Minimum, float[] Maximum) GetBounds(float[] numbers, int components)
    {
        var minimum = numbers.AsSpan(0, components).ToArray();
        var maximum = numbers.AsSpan(0, components).ToArray();
        for (var i = components; i < numbers.Length; i++)
        {
            var component = i % components;
            minimum[component] = Math.Min(minimum[component], numbers[i]);
            maximum[component] = Math.Max(maximum[component], numbers[i]);
        }

        return (minimum, maximum);
    }

    private static byte[] Pad(
        byte[] elements,
        int count,
        int elementSize,
        int stride)
    {
        var padded = new byte[count * stride];
        for (var i = 0; i < count; i++)
        {
            elements.AsSpan(i * elementSize, elementSize).CopyTo(padded.AsSpan(i * stride));
        }

        return padded;
    }
}
