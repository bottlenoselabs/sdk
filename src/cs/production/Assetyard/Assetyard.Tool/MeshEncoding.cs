// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Compresses accessors' elements with KHR_meshopt_compression, with meshoptimizer: each kind of data with the filter that suits it,
///     and with as many bits as realistic models need. The filters make the data smaller, at a precision that's chosen here.
/// </summary>
internal static class MeshEncoding
{
    /// <summary>
    ///     KHR_meshopt_compression's mode for any data: vertices, animations and the rest.
    /// </summary>
    public const string AttributesMode = "ATTRIBUTES";

    /// <summary>
    ///     KHR_meshopt_compression's mode for the indices of triangles.
    /// </summary>
    public const string TrianglesMode = "TRIANGLES";

    /// <summary>
    ///     KHR_meshopt_compression's mode for other indices, such as of lines.
    /// </summary>
    public const string IndicesMode = "INDICES";

    /// <summary>
    ///     KHR_meshopt_compression's filter that's none.
    /// </summary>
    public const string NoFilter = "NONE";

    /// <summary>
    ///     The target of buffer views of vertices: GL_ARRAY_BUFFER.
    /// </summary>
    public const int VertexTarget = 34962;

    /// <summary>
    ///     The target of buffer views of indices: GL_ELEMENT_ARRAY_BUFFER.
    /// </summary>
    public const int IndexTarget = 34963;

    /// <summary>
    ///     The bits of each position's components, with their sign, relative to the largest of them: 0.03 millimeters or less for
    ///     vertices within a meter of the model's origin, and a quarter of a millimeter at 10 meters.
    /// </summary>
    public const int PositionBits = 17;

    /// <summary>
    ///     The bits of normals and tangents, which smooth surfaces need more of than the 8 bits that are common: banding shows in their
    ///     reflections.
    /// </summary>
    public const int NormalBits = 12;

    /// <summary>
    ///     The bits of texture coordinates, with their sign: from -1 to 1, a sixteenth of a texel of a 4096 by 4096 texture.
    /// </summary>
    public const int TextureCoordinateBits = 17;

    /// <summary>
    ///     The bits of how morph targets move normals and tangents, with their sign: from -1 to 1, about a 4000th.
    /// </summary>
    public const int NormalDeltaBits = 13;

    /// <summary>
    ///     The bits of animations' rotations: as many as the filter has, as bones' errors add up along a chain of them.
    /// </summary>
    public const int RotationBits = 16;

    /// <summary>
    ///     The bits of animations' translations and scales, with their sign, relative to the largest of each vector's components.
    /// </summary>
    public const int VectorBits = 20;

    private const string ExponentialFilter = "EXPONENTIAL";
    private const string OctahedralFilter = "OCTAHEDRAL";
    private const string QuaternionFilter = "QUATERNION";

    // The filters of unit vectors and quaternions write 2 bytes for each of their 4 components, and so do colors
    private const int FilterStride = 8;

    /// <summary>
    ///     Compresses elements as they are, without a filter: those of vertices each padded to a multiple of 4 bytes. Other data can't
    ///     be padded, so when its elements aren't a multiple of 4 bytes, it isn't compressed.
    /// </summary>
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

    /// <summary>
    ///     Compresses floats with the EXPONENTIAL filter: each as a mantissa of <paramref name="bits" /> bits, with its sign, and an
    ///     exponent, which <paramref name="mode" /> can share. They stay floats.
    /// </summary>
    /// <param name="numbers">The floats: finite.</param>
    /// <param name="count">The number of elements.</param>
    /// <param name="type">The accessor's type, such as VEC3.</param>
    /// <param name="bits">The bits of each mantissa.</param>
    /// <param name="mode">Which numbers share an exponent.</param>
    /// <param name="isVertex">Whether they're vertices.</param>
    /// <param name="hasBounds">Whether the accessor has bounds, which positions need.</param>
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
            // Of the numbers that a loader gets, which aren't quite the same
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

    /// <summary>
    ///     Compresses unit vectors, normals or tangents, with the OCTAHEDRAL filter, to 16-bit normalized integers.
    /// </summary>
    /// <param name="vectors">X, Y, Z and W of each vector. W, the handedness of tangents, stays as it is.</param>
    /// <param name="count">The number of vectors.</param>
    /// <param name="type">VEC3 for normals, or VEC4 for tangents.</param>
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

    /// <summary>
    ///     Compresses rotations, unit quaternions, with the QUATERNION filter, to 16-bit normalized integers.
    /// </summary>
    /// <param name="quaternions">X, Y, Z and W of each.</param>
    /// <param name="count">The number of quaternions.</param>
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

    /// <summary>
    ///     Compresses vertex colors as 16-bit normalized integers, red, green, blue and alpha, which are linear, so dark ones need more
    ///     than 8 bits. Without the COLOR filter, which would make them smaller: Blender 5.3 decodes it as the EXPONENTIAL filter, so it
    ///     would import the colors wrong.
    /// </summary>
    /// <param name="colors">Red, green, blue and alpha of each, from 0 to 1.</param>
    /// <param name="count">The number of colors.</param>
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

    /// <summary>
    ///     Compresses the indices of triangles: 2 bytes each when they fit, or 4.
    /// </summary>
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

    /// <summary>
    ///     Compresses other indices, such as those of lines: 2 bytes each when they fit, or 4.
    /// </summary>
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

    /// <summary>
    ///     Gets the least and greatest value of each component.
    /// </summary>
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
