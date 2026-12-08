// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     The triangles of a mesh that use one material, a glTF primitive, with their vertices and morph targets. <see cref="Optimize" />
///     makes it ready for the GPU, with meshoptimizer: it merges vertices that are the same, makes levels of detail, orders the triangles
///     and vertices for the GPU's caches, and compresses it all.
/// </summary>
internal sealed class MeshPrimitive
{
    /// <summary>
    ///     The fewest triangles that a level of detail is made for: below that, drawing fewer triangles saves too little.
    /// </summary>
    public const int MinimumLevelTriangles = 64;

    /// <summary>
    ///     The most levels of detail, after the primitive itself: each has about half the triangles of the one before.
    /// </summary>
    public const int MaximumLevels = 7;

    // How much a change in an attribute counts in the simplifier, compared to moving the vertex by as much in the units of the model.
    // From meshoptimizer's documentation: a little for normals, and fully for colors, which have no texture to keep them
    private const float NormalWeight = 0.5f;
    private const float ColorWeight = 1f;

    private const string Position = "POSITION";
    private const string Normal = "NORMAL";
    private const string Tangent = "TANGENT";
    private const string TextureCoordinatePrefix = "TEXCOORD_";
    private const string ColorPrefix = "COLOR_";
    private const string JointsPrefix = "JOINTS_";
    private const string WeightsPrefix = "WEIGHTS_";

    /// <summary>
    ///     Gets the attributes of the vertices, the primitive's own and its morph targets'.
    /// </summary>
    public required IReadOnlyList<VertexStream> Streams { get; init; }

    /// <summary>
    ///     Gets the triangles: three indices of vertices each.
    /// </summary>
    public required uint[] Indices { get; init; }

    /// <summary>
    ///     Gets the number of vertices.
    /// </summary>
    public required int VertexCount { get; init; }

    /// <summary>
    ///     Gets whether the levels of detail keep the vertices at the mesh's open edges where they are: when the mesh has other primitives,
    ///     which can meet this one there.
    /// </summary>
    public required bool LocksBorder { get; init; }

    /// <summary>
    ///     Optimizes and compresses the primitive.
    /// </summary>
    public OptimizedPrimitive Optimize()
    {
        var mergeRemap = MergeVertices(out var vertexCount);
        var streams = Streams.Select(stream => stream with { Elements = Remap(stream.Elements, stream.ElementSize, mergeRemap, vertexCount) }).ToList();
        var indices = Remap(Indices, mergeRemap);

        MeshOptimizer.OptimizeVertexCache(indices, vertexCount);
        var levels = MakeLevelsOfDetail(streams, indices, vertexCount);

        // The vertices in the order that the triangles first use them, from those of the coarsest level of detail, so each level uses as
        // few of them as it can, from the start
        var allIndices = levels.AsEnumerable().Reverse().SelectMany(level => level.Indices).Concat(indices).ToArray();
        var fetchRemap = new uint[vertexCount];
        vertexCount = MeshOptimizer.OptimizeVertexFetchRemap(fetchRemap, allIndices, vertexCount);
        streams = streams.Select(stream => stream with { Elements = Remap(stream.Elements, stream.ElementSize, fetchRemap, vertexCount) }).ToList();
        indices = Remap(indices, fetchRemap);
        levels = levels.Select(level => level with { Indices = Remap(level.Indices, fetchRemap) }).ToList();

        var hasOneWeights = streams.Count(stream => stream.Target < 0 && stream.Semantic.StartsWith(WeightsPrefix, StringComparison.Ordinal)) == 1;
        var attributes = streams.ToDictionary(stream => stream.Accessor, stream => Encode(stream, vertexCount, hasOneWeights));
        var isQuantized = streams.Any(stream => stream.Target < 0 && stream.Semantic is Normal or Tangent && attributes[stream.Accessor].ComponentType == GltfAccessors.Short);
        return new OptimizedPrimitive(
            attributes,
            MeshEncoding.EncodeTriangles(indices, vertexCount),
            levels.Select(level => (MeshEncoding.EncodeTriangles(level.Indices, vertexCount), level.Error)).ToList(),
            isQuantized);
    }

    // Each vertex's index in the vertices that are left: those that are the same in every stream are one vertex, those that no triangle
    // uses are left out (uint.MaxValue), and the others are in the order that the triangles first use them
    private uint[] MergeVertices(out int vertexCount)
    {
        var remap = new uint[VertexCount];
        Array.Fill(remap, uint.MaxValue);
        var merged = new Dictionary<int, uint>(new VertexComparer(Streams));
        var next = 0u;
        foreach (var index in Indices)
        {
            if (remap[index] != uint.MaxValue)
            {
                continue;
            }

            if (!merged.TryGetValue((int)index, out var newIndex))
            {
                newIndex = next++;
                merged.Add((int)index, newIndex);
            }

            remap[index] = newIndex;
        }

        vertexCount = (int)next;
        return remap;
    }

    // Versions with half the triangles of the one before, as long as the simplifier can make one that has much fewer, and the error
    // of each: how far its triangles are from the primitive's, in the units of the model, at most
    private List<LevelOfDetail> MakeLevelsOfDetail(
        List<VertexStream> streams,
        uint[] indices,
        int vertexCount)
    {
        var levels = new List<LevelOfDetail>();
        if (indices.Length / 3 < 2 * MinimumLevelTriangles)
        {
            return levels;
        }

        var positions = GltfAccessors.ToFloats(streams.First(stream => stream.Target < 0 && stream.Semantic == Position).Elements, GltfAccessors.Float, isNormalized: false);
        var (attributes, weights) = GetSimplifierAttributes(streams, vertexCount);
        var options = MeshOptimizer.SimplifyOptions.Prune | MeshOptimizer.SimplifyOptions.ErrorAbsolute | MeshOptimizer.SimplifyOptions.ErrorClamped;
        if (LocksBorder)
        {
            options |= MeshOptimizer.SimplifyOptions.LockBorder;
        }

        var isDeformed = streams.Any(stream => stream.Target >= 0 || stream.Semantic.StartsWith(JointsPrefix, StringComparison.Ordinal));
        if (isDeformed)
        {
            options |= MeshOptimizer.SimplifyOptions.Regularize;
        }

        // Each level is simplified from the one before, which meshoptimizer's documentation says keeps attributes better and changes
        // less from level to level, so the errors add up
        var previous = indices;
        var error = 0f;
        while (levels.Count < MaximumLevels)
        {
            var targetTriangles = previous.Length / 3 / 2;
            if (targetTriangles < MinimumLevelTriangles)
            {
                break;
            }

            var simplified = new uint[previous.Length];
            var levelOptions = levels.Count > 0 ? options | MeshOptimizer.SimplifyOptions.Sparse : options;
            var count = MeshOptimizer.SimplifyWithAttributes(simplified, previous, positions, attributes, weights, targetTriangles * 3, levelOptions, out var levelError);

            // Stuck, such as at the mesh's seams: a level with as many triangles as the one before saves nothing
            if (count == 0 || count > previous.Length * 3 / 4)
            {
                break;
            }

            error += levelError;
            var level = simplified.AsSpan(0, count).ToArray();
            MeshOptimizer.OptimizeVertexCache(level, vertexCount);
            levels.Add(new LevelOfDetail(level, error));
            previous = level;
        }

        return levels;
    }

    // Normals, and colors multiplied by their alpha, for each vertex; and how much each counts
    private static (float[] Attributes, float[] Weights) GetSimplifierAttributes(List<VertexStream> streams, int vertexCount)
    {
        var normal = streams.FirstOrDefault(stream => stream.Target < 0 && stream.Semantic == Normal && stream.Type == "VEC3" && stream.HasFloats);
        var color = streams.FirstOrDefault(stream => stream.Target < 0 && stream.Semantic == ColorPrefix + "0" && stream.Type is "VEC3" or "VEC4" && stream.HasFloats);
        var weights = new List<float>();
        if (normal != null)
        {
            weights.AddRange([NormalWeight, NormalWeight, NormalWeight]);
        }

        if (color != null)
        {
            weights.AddRange([ColorWeight, ColorWeight, ColorWeight]);
        }

        var count = weights.Count;
        var attributes = new float[vertexCount * count];
        if (normal != null)
        {
            var normals = normal.ToFloats();
            for (var vertex = 0; vertex < vertexCount; vertex++)
            {
                normals.AsSpan(vertex * 3, 3).CopyTo(attributes.AsSpan(vertex * count));
            }
        }

        if (color != null)
        {
            var colors = color.ToFloats();
            var components = color.Type == "VEC4" ? 4 : 3;
            var offset = normal != null ? 3 : 0;
            for (var vertex = 0; vertex < vertexCount; vertex++)
            {
                var alpha = components == 4 ? colors[(vertex * 4) + 3] : 1f;
                for (var component = 0; component < 3; component++)
                {
                    attributes[(vertex * count) + offset + component] = colors[(vertex * components) + component] * alpha;
                }
            }
        }

        return (attributes, weights.ToArray());
    }

    // Each attribute with the filter and the precision that suit it; as it is, when it's something else
    private static EncodedAccessor Encode(
        VertexStream stream,
        int vertexCount,
        bool hasOneWeights)
    {
        var isFloat = stream.ComponentType == GltfAccessors.Float && !stream.IsNormalized;
        var semantic = stream.Semantic;
        var type = stream.Type;
        if (stream.Target < 0)
        {
            if (semantic == Position && isFloat && type == "VEC3")
            {
                // Each position's components share an exponent: positions that are the same in other primitives stay the same, so
                // there are no cracks between them
                return MeshEncoding.EncodeExponential(stream.ToFloats(), vertexCount, type, MeshEncoding.PositionBits, MeshOptimizer.ExponentMode.SharedVector, isVertex: true, hasBounds: true);
            }

            if (semantic == Normal && stream.HasFloats && type == "VEC3" && GetUnitVectors(stream.ToFloats(), 3) is { } normals)
            {
                return MeshEncoding.EncodeOctahedral(normals, vertexCount, type);
            }

            if (semantic == Tangent && stream.HasFloats && type == "VEC4" && GetUnitVectors(stream.ToFloats(), 4) is { } tangents)
            {
                return MeshEncoding.EncodeOctahedral(tangents, vertexCount, type);
            }

            if (semantic.StartsWith(TextureCoordinatePrefix, StringComparison.Ordinal) && stream.HasFloats && type == "VEC2" && GetFinite(stream.ToFloats()) is { } coordinates)
            {
                return MeshEncoding.EncodeExponential(coordinates, vertexCount, type, MeshEncoding.TextureCoordinateBits, MeshOptimizer.ExponentMode.Clamped, isVertex: true, hasBounds: false);
            }

            if (semantic.StartsWith(ColorPrefix, StringComparison.Ordinal) && stream.HasFloats && type is "VEC3" or "VEC4" && GetColors(stream.ToFloats(), type == "VEC4" ? 4 : 3) is { } colors)
            {
                return MeshEncoding.EncodeColors(colors, vertexCount);
            }

            if (semantic.StartsWith(WeightsPrefix, StringComparison.Ordinal) && hasOneWeights && isFloat && type == "VEC4" && QuantizeWeights(stream.ToFloats()) is { } weights)
            {
                return MeshEncoding.EncodeUnchanged(weights, vertexCount, GltfAccessors.UnsignedShort, type, isNormalized: true, isVertex: true, keepsBounds: false);
            }
        }
        else if (isFloat)
        {
            // How much morph targets move each vertex
            if (semantic == Position && type == "VEC3")
            {
                return MeshEncoding.EncodeExponential(stream.ToFloats(), vertexCount, type, MeshEncoding.PositionBits, MeshOptimizer.ExponentMode.SharedVector, isVertex: true, hasBounds: true);
            }

            if (semantic is Normal or Tangent && type == "VEC3" && GetFinite(stream.ToFloats()) is { } directions)
            {
                return MeshEncoding.EncodeExponential(directions, vertexCount, type, MeshEncoding.NormalDeltaBits, MeshOptimizer.ExponentMode.Clamped, isVertex: true, hasBounds: false);
            }

            if (semantic.StartsWith(TextureCoordinatePrefix, StringComparison.Ordinal) && type == "VEC2" && GetFinite(stream.ToFloats()) is { } coordinates)
            {
                return MeshEncoding.EncodeExponential(coordinates, vertexCount, type, MeshEncoding.TextureCoordinateBits, MeshOptimizer.ExponentMode.Clamped, isVertex: true, hasBounds: false);
            }
        }

        // Vertices were merged and left out, so the bounds may not be the same
        return MeshEncoding.EncodeUnchanged(stream.Elements, vertexCount, stream.ComponentType, type, stream.IsNormalized, isVertex: true, keepsBounds: false);
    }

    // X, Y, Z and W of each vector, for the octahedral filter, with Z pointing forward when it's no direction at all; or null, when they
    // aren't numbers
    private static float[]? GetUnitVectors(float[] numbers, int components)
    {
        if (GetFinite(numbers) == null)
        {
            return null;
        }

        var count = numbers.Length / components;
        var vectors = new float[count * 4];
        for (var i = 0; i < count; i++)
        {
            var vector = vectors.AsSpan(i * 4, 4);
            numbers.AsSpan(i * components, components).CopyTo(vector);
            if (vector[0] == 0 && vector[1] == 0 && vector[2] == 0)
            {
                vector[2] = 1;
            }
        }

        return vectors;
    }

    // Red, green, blue and alpha of each color, for the color filter; or null, when some aren't from 0 to 1, which it can't keep
    private static float[]? GetColors(float[] numbers, int components)
    {
        if (numbers.Any(number => !(number is >= 0 and <= 1)))
        {
            return null;
        }

        var count = numbers.Length / components;
        var colors = new float[count * 4];
        for (var i = 0; i < count; i++)
        {
            numbers.AsSpan(i * components, components).CopyTo(colors.AsSpan(i * 4));
            if (components == 3)
            {
                colors[(i * 4) + 3] = 1;
            }
        }

        return colors;
    }

    // The exponential filter only takes finite numbers
    private static float[]? GetFinite(float[] numbers)
    {
        return numbers.All(float.IsFinite) ? numbers : null;
    }

    // Skin weights as 16-bit normalized integers, which glTF says add up to exactly 65535 for each vertex; or null, when they don't add
    // up to more than 0, which a vertex without bones does in some models
    private static byte[]? QuantizeWeights(float[] weights)
    {
        var quantized = new byte[weights.Length * sizeof(ushort)];
        var values = new int[4];
        for (var vertex = 0; vertex < weights.Length / 4; vertex++)
        {
            var vertexWeights = weights.AsSpan(vertex * 4, 4);
            var sum = 0f;
            foreach (var weight in vertexWeights)
            {
                if (!float.IsFinite(weight) || weight < 0)
                {
                    return null;
                }

                sum += weight;
            }

            if (sum <= 0)
            {
                return null;
            }

            // Rounding leaves the sum a little off, which the largest weight makes up for
            var total = 0;
            var largest = 0;
            for (var i = 0; i < 4; i++)
            {
                values[i] = (int)MathF.Round(vertexWeights[i] / sum * ushort.MaxValue);
                total += values[i];
                largest = values[i] > values[largest] ? i : largest;
            }

            values[largest] += ushort.MaxValue - total;
            for (var i = 0; i < 4; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(quantized.AsSpan(((vertex * 4) + i) * sizeof(ushort)), (ushort)values[i]);
            }
        }

        return quantized;
    }

    private static byte[] Remap(
        byte[] elements,
        int elementSize,
        uint[] remap,
        int count)
    {
        var result = new byte[count * elementSize];
        for (var vertex = 0; vertex < remap.Length; vertex++)
        {
            if (remap[vertex] != uint.MaxValue)
            {
                elements.AsSpan(vertex * elementSize, elementSize).CopyTo(result.AsSpan((int)remap[vertex] * elementSize));
            }
        }

        return result;
    }

    private static uint[] Remap(uint[] indices, uint[] remap)
    {
        return indices.Select(index => remap[index]).ToArray();
    }

    // A level of detail: its triangles, and how far they are from the primitive's
    private sealed record LevelOfDetail(uint[] Indices, float Error);

    // Vertices are the same when their bytes are the same in every stream
    private sealed class VertexComparer(IReadOnlyList<VertexStream> streams) : IEqualityComparer<int>
    {
        public bool Equals(int x, int y)
        {
            foreach (var stream in streams)
            {
                if (!stream.GetElement(x).SequenceEqual(stream.GetElement(y)))
                {
                    return false;
                }
            }

            return true;
        }

        public int GetHashCode(int obj)
        {
            var hash = default(HashCode);
            foreach (var stream in streams)
            {
                hash.AddBytes(stream.GetElement(obj));
            }

            return hash.ToHashCode();
        }
    }
}

/// <summary>
///     A vertex attribute of a primitive, or of one of its morph targets: what glTF says it is, and each vertex's value.
/// </summary>
/// <param name="Accessor">The index of its accessor.</param>
/// <param name="Target">The index of its morph target, or -1 when it's the primitive's own.</param>
/// <param name="Semantic">Its name, such as POSITION or TEXCOORD_0.</param>
/// <param name="ComponentType">Its component type: one of <see cref="GltfAccessors" />' constants.</param>
/// <param name="Type">Its accessor's type, such as VEC3.</param>
/// <param name="IsNormalized">Whether its components are normalized integers.</param>
/// <param name="Elements">Each vertex's value, one after the other.</param>
internal sealed record VertexStream(
    int Accessor,
    int Target,
    string Semantic,
    int ComponentType,
    string Type,
    bool IsNormalized,
    byte[] Elements)
{
    /// <summary>
    ///     Gets the size of each vertex's value, in bytes.
    /// </summary>
    public int ElementSize => GltfAccessors.GetElementSize(ComponentType, Type);

    /// <summary>
    ///     Gets whether its components are floats, or integers that stand for them.
    /// </summary>
    public bool HasFloats => ComponentType == GltfAccessors.Float || IsNormalized;

    /// <summary>
    ///     Gets a vertex's value.
    /// </summary>
    public ReadOnlySpan<byte> GetElement(int vertex)
    {
        var size = ElementSize;
        return Elements.AsSpan(vertex * size, size);
    }

    /// <summary>
    ///     Gets each component as a float.
    /// </summary>
    public float[] ToFloats()
    {
        return GltfAccessors.ToFloats(Elements, ComponentType, IsNormalized);
    }
}

/// <summary>
///     A primitive that <see cref="MeshPrimitive.Optimize" /> optimized and compressed.
/// </summary>
/// <param name="Attributes">Its vertices' attributes and its morph targets', by the index of their accessors.</param>
/// <param name="Indices">Its triangles.</param>
/// <param name="LevelsOfDetail">The triangles of each of its levels of detail, and how far they are from its own, in the units of the model.</param>
/// <param name="IsQuantized">Whether its normals or tangents are integers, which glTF needs KHR_mesh_quantization for.</param>
internal sealed record OptimizedPrimitive(
    IReadOnlyDictionary<int, EncodedAccessor> Attributes,
    EncodedAccessor Indices,
    IReadOnlyList<(EncodedAccessor Indices, float Error)> LevelsOfDetail,
    bool IsQuantized);
