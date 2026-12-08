// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Numerics;
using bottlenoselabs.DnaEngine.Models3D.Gltf;

namespace bottlenoselabs.Assetyard.Tests;

/// <summary>
///     Compressing with meshoptimizer, as Assetyard does, and decompressing with DNA Engine's decoder of KHR_meshopt_compression, which
///     is written from the specification: it decompresses what meshoptimizer's own decoder does, with every mode, filter and version, and
///     data of each kind that the codec has a way to compress. Needs meshoptimizer next to the tests (ext/build-meshoptimizer.sh), and is
///     skipped without it.
/// </summary>
public sealed class MeshCompressionTests
{
    private static readonly int[] Strides = [4, 8, 12, 16, 20, 28, 32, 64, 100, 128, 256];

    // Around the groups of 16 elements and the blocks of up to 256
    private static readonly int[] Counts = [1, 15, 16, 17, 100, 256, 257, 1000];

    // The kinds of vertex data, which the codec compresses each in its own way
    private enum DataKind
    {
        /// <summary>
        ///     Random bytes, which can't be compressed.
        /// </summary>
        Random,

        /// <summary>
        ///     Zeros.
        /// </summary>
        Zeros,

        /// <summary>
        ///     Floats that change a little from each element to the next, like the positions of vertices in order.
        /// </summary>
        SmoothFloats,

        /// <summary>
        ///     16-bit integers that grow.
        /// </summary>
        GrowingShorts,

        /// <summary>
        ///     Bytes that are mostly the same, and sometimes jump.
        /// </summary>
        Steps
    }

    internal static bool HasMeshOptimizer => File.Exists(Path.Combine(
        AppContext.BaseDirectory,
        "meshoptimizer",
        OperatingSystem.IsWindows() ? "meshoptimizer.dll" : OperatingSystem.IsMacOS() ? "libmeshoptimizer.dylib" : "libmeshoptimizer.so"));

    [Fact]
    public void DecodesVerticesAsMeshOptimizerDoes()
    {
        Assert.SkipUnless(HasMeshOptimizer, "Needs meshoptimizer: run ext/build-meshoptimizer.sh");
        var random = new TestRandom(1);
        foreach (var (kind, stride) in Enum.GetValues<DataKind>().SelectMany(kind => Strides.Select(stride => (kind, stride))))
        {
            foreach (var count in Counts)
            {
                var data = MakeData(kind, count, stride, random);

                // Version 0 has one way; version 1's levels try more of its ways
                (int Version, int Level)[] codecs = [(0, 2), (1, 0), (1, 1), (1, 2), (1, 3)];
                foreach (var (version, level) in codecs)
                {
                    var encoded = MeshOptimizer.EncodeVertices(data, count, stride, level, version);
                    var expected = new byte[data.Length];
                    Assert.True(MeshOptimizer.DecodeVertices(expected, count, stride, encoded));
                    Assert.Equal(data, expected);

                    var actual = new byte[data.Length];
                    MeshDecoder.Decode(encoded, actual, count, stride, "ATTRIBUTES", "NONE");
                    Assert.True(
                        data.AsSpan().SequenceEqual(actual),
                        $"{kind}: {count} elements of {stride} bytes, version {version}, level {level}: first difference at byte {data.AsSpan().CommonPrefixLength(actual)}");
                }
            }
        }
    }

    [Fact]
    public void DecodesTrianglesAsMeshOptimizerDoes()
    {
        Assert.SkipUnless(HasMeshOptimizer, "Needs meshoptimizer: run ext/build-meshoptimizer.sh");
        foreach (var (name, indices, vertexCount) in MakeMeshes())
        {
            foreach (var stride in vertexCount <= ushort.MaxValue ? [2, 4] : new[] { 4 })
            {
                var encoded = MeshOptimizer.EncodeIndices(indices, vertexCount);
                var expected = new byte[indices.Length * stride];
                Assert.True(MeshOptimizer.DecodeIndices(expected, indices.Length, stride, encoded));
                var actual = new byte[expected.Length];
                MeshDecoder.Decode(encoded, actual, indices.Length, stride, "TRIANGLES", "NONE");
                Assert.True(expected.AsSpan().SequenceEqual(actual), $"{name}, {stride} bytes each: first difference at byte {expected.AsSpan().CommonPrefixLength(actual)}");

                // The same triangles, in the same order, though each may start at another of its corners
                var decoded = ReadIndices(actual, stride);
                for (var i = 0; i < indices.Length; i += 3)
                {
                    Assert.Contains(
                        (decoded[i], decoded[i + 1], decoded[i + 2]),
                        new[] { (indices[i], indices[i + 1], indices[i + 2]), (indices[i + 1], indices[i + 2], indices[i]), (indices[i + 2], indices[i], indices[i + 1]) });
                }
            }
        }
    }

    [Fact]
    public void DecodesIndexSequencesAsMeshOptimizerDoes()
    {
        Assert.SkipUnless(HasMeshOptimizer, "Needs meshoptimizer: run ext/build-meshoptimizer.sh");
        var random = new TestRandom(2);
        uint[][] sequences =
        [
            [0],
            [.. Enumerable.Range(0, 1000).Select(i => (uint)i)],
            [.. Enumerable.Range(0, 1000).Select(i => (uint)(i % 2 == 0 ? i : 5000 - i))],
            [.. Enumerable.Range(0, 1000).Select(_ => (uint)random.Next(60000))],
            // The codec's deltas are from -2^30 to 2^30
            [.. Enumerable.Range(0, 1000).Select(_ => (uint)random.Next(1 << 29))]
        ];
        foreach (var indices in sequences)
        {
            var vertexCount = (int)indices.Max() + 1;
            foreach (var stride in vertexCount <= ushort.MaxValue ? [2, 4] : new[] { 4 })
            {
                var encoded = MeshOptimizer.EncodeIndexSequence(indices, vertexCount);
                var expected = new byte[indices.Length * stride];
                Assert.True(MeshOptimizer.DecodeIndexSequence(expected, indices.Length, stride, encoded));
                Assert.Equal(indices, ReadIndices(expected, stride));
                var actual = new byte[expected.Length];
                MeshDecoder.Decode(encoded, actual, indices.Length, stride, "INDICES", "NONE");
                Assert.Equal(expected, actual);
            }
        }
    }

    // The specification lets them differ by 1 in the last place, but the exponential filter
    [Fact]
    public void DecodesFiltersAsMeshOptimizerDoes()
    {
        Assert.SkipUnless(HasMeshOptimizer, "Needs meshoptimizer: run ext/build-meshoptimizer.sh");
        var random = new TestRandom(3);
        const int count = 1000;
        foreach (var (stride, bits) in new[] { (4, 2), (4, 5), (4, 8), (8, 8), (8, 10), (8, 12), (8, 16) })
        {
            var vectors = MakeUnitVectors(count, random, hasHandedness: true);
            var filtered = new byte[count * stride];
            MeshOptimizer.EncodeOctahedralFilter(filtered, stride, bits, vectors);
            CheckFilter(filtered, stride, "OCTAHEDRAL", data => MeshOptimizer.DecodeOctahedralFilter(data, stride), $"octahedral, {bits} bits");
        }

        foreach (var bits in new[] { 4, 8, 12, 16 })
        {
            var quaternions = MakeUnitVectors(count, random, hasHandedness: false);
            var filtered = new byte[count * 8];
            MeshOptimizer.EncodeQuaternionFilter(filtered, bits, quaternions);
            CheckFilter(filtered, 8, "QUATERNION", data => MeshOptimizer.DecodeQuaternionFilter(data), $"quaternions, {bits} bits");
        }

        foreach (var mode in Enum.GetValues<MeshOptimizer.ExponentMode>())
        {
            foreach (var (stride, bits) in new[] { (4, 1), (8, 10), (12, 17), (16, 24) })
            {
                // From tiny to large, and some 0
                var numbers = Enumerable.Range(0, count * stride / 4)
                    .Select(i => i % 7 == 0 ? 0 : (random.Next(2_000_001) - 1_000_000) * MathF.Pow(2, random.Next(40) - 30))
                    .ToArray();
                var filtered = new byte[numbers.Length * 4];
                MeshOptimizer.EncodeExponentialFilter(filtered, stride, bits, numbers, mode);
                CheckFilter(filtered, stride, "EXPONENTIAL", data => MeshOptimizer.DecodeExponentialFilter(data, stride), $"exponential, {mode}, {bits} bits", isExact: true);
            }
        }

        foreach (var (stride, bits) in new[] { (4, 2), (4, 6), (4, 8), (8, 9), (8, 12), (8, 16) })
        {
            var colors = Enumerable.Range(0, count * 4).Select(_ => random.Next(1001) / 1000f).ToArray();
            var filtered = new byte[count * stride];
            MeshOptimizer.EncodeColorFilter(filtered, stride, bits, colors);
            CheckFilter(filtered, stride, "COLOR", data => MeshOptimizer.DecodeColorFilter(data, stride), $"colors, {bits} bits", isSigned: false);
        }
    }

    [Fact]
    public void RefusesDamagedData()
    {
        Assert.SkipUnless(HasMeshOptimizer, "Needs meshoptimizer: run ext/build-meshoptimizer.sh");
        var data = MakeData(DataKind.SmoothFloats, 100, 12, new TestRandom(4));
        var vertices = MeshOptimizer.EncodeVertices(data, 100, 12);
        var (_, indices, vertexCount) = MakeMeshes().First();
        var triangles = MeshOptimizer.EncodeIndices(indices, vertexCount);
        var destination = new byte[data.Length];
        var indexDestination = new byte[indices.Length * 4];

        // Cut short, with a byte too many, or with another header
        Assert.Throws<InvalidDataException>(() => MeshDecoder.Decode(vertices.AsSpan(0, vertices.Length - 1), destination, 100, 12, "ATTRIBUTES", "NONE"));
        Assert.Throws<InvalidDataException>(() => MeshDecoder.Decode([.. vertices[..^24], 0, .. vertices[^24..]], destination, 100, 12, "ATTRIBUTES", "NONE"));
        Assert.Throws<InvalidDataException>(() => MeshDecoder.Decode([0xb1, .. vertices[1..]], destination, 100, 12, "ATTRIBUTES", "NONE"));
        Assert.Throws<InvalidDataException>(() => MeshDecoder.Decode(triangles.AsSpan(0, triangles.Length - 17), indexDestination, indices.Length, 4, "TRIANGLES", "NONE"));
        Assert.Throws<InvalidDataException>(() => MeshDecoder.Decode([], indexDestination, indices.Length, 4, "TRIANGLES", "NONE"));

        // What the specification doesn't allow
        Assert.Throws<InvalidDataException>(() => MeshDecoder.Decode(vertices, destination, 100, 12, "ATTRIBUTES", "QUATERNION"));
        Assert.Throws<InvalidDataException>(() => MeshDecoder.Decode(triangles, indexDestination, indices.Length, 4, "TRIANGLES", "EXPONENTIAL"));
        Assert.Throws<InvalidDataException>(() => MeshDecoder.Decode(vertices, destination, 100, 12, "OTHER", "NONE"));
        Assert.Throws<InvalidDataException>(() => MeshDecoder.Decode(vertices, destination.AsSpan(1), 100, 12, "ATTRIBUTES", "NONE"));

        // Random bytes after a header can be anything, which must not read or write outside of the spans
        var random = new TestRandom(5);
        for (var i = 0; i < 1000; i++)
        {
            var bytes = new byte[random.Next(200)];
            random.NextBytes(bytes);
            if (bytes.Length > 0)
            {
                bytes[0] = (byte)(i % 3 == 0 ? 0xa1 : i % 3 == 1 ? 0xe1 : 0xd1);
            }

            var mode = i % 3 == 0 ? "ATTRIBUTES" : i % 3 == 1 ? "TRIANGLES" : "INDICES";
            try
            {
                MeshDecoder.Decode(bytes, new byte[48 * 4], 48, 4, mode, "NONE");
            }
            catch (InvalidDataException)
            {
                // Damaged, as expected
            }
        }
    }

    // Decodes filtered data both ways: compressed, decompressed and filtered by DNA Engine, and by meshoptimizer
    private static void CheckFilter(
        byte[] filtered,
        int stride,
        string filter,
        Action<byte[]> decodeFilter,
        string what,
        bool isExact = false,
        bool isSigned = true)
    {
        var count = filtered.Length / stride;
        var encoded = MeshOptimizer.EncodeVertices(filtered, count, stride);
        var expected = filtered.ToArray();
        decodeFilter(expected);
        var actual = new byte[filtered.Length];
        MeshDecoder.Decode(encoded, actual, count, stride, "ATTRIBUTES", filter);
        if (isExact)
        {
            var difference = expected.AsSpan().CommonPrefixLength(actual) / 4 * 4;
            if (difference < expected.Length)
            {
                Assert.Fail(
                    $"{what}: number {difference / 4} is {BinaryPrimitives.ReadSingleLittleEndian(actual.AsSpan(difference))}, and meshoptimizer's " +
                    $"{BinaryPrimitives.ReadSingleLittleEndian(expected.AsSpan(difference))}, from 0x{BinaryPrimitives.ReadUInt32LittleEndian(filtered.AsSpan(difference)):x8}");
            }

            return;
        }

        var componentSize = stride / 4;
        for (var i = 0; i < filtered.Length; i += componentSize)
        {
            var expectedValue = ReadComponent(expected.AsSpan(i), componentSize, isSigned);
            var actualValue = ReadComponent(actual.AsSpan(i), componentSize, isSigned);
            Assert.True(Math.Abs(expectedValue - actualValue) <= 1, $"{what}: component {i / componentSize} is {actualValue}, and meshoptimizer's {expectedValue}");
        }
    }

    private static int ReadComponent(
        ReadOnlySpan<byte> bytes,
        int size,
        bool isSigned)
    {
        return (size, isSigned) switch
        {
            (1, true) => (sbyte)bytes[0],
            (1, false) => bytes[0],
            (_, true) => BinaryPrimitives.ReadInt16LittleEndian(bytes),
            _ => BinaryPrimitives.ReadUInt16LittleEndian(bytes)
        };
    }

    private static byte[] MakeData(
        DataKind kind,
        int count,
        int stride,
        TestRandom random)
    {
        var data = new byte[count * stride];
        switch (kind)
        {
            case DataKind.Random:
                random.NextBytes(data);
                break;
            case DataKind.SmoothFloats:
                for (var i = 0; i < data.Length / 4; i++)
                {
                    var element = i / (stride / 4);
                    var component = i % (stride / 4);
                    BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(i * 4), MathF.Sin((element * 0.01f) + component) * (component + 1) * 3.7f);
                }

                break;
            case DataKind.GrowingShorts:
                for (var i = 0; i < data.Length / 2; i++)
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i * 2), (ushort)((i / (stride / 2) * 3) + (i % (stride / 2) * 1000)));
                }

                break;
            case DataKind.Steps:
                for (var i = 0; i < data.Length; i++)
                {
                    data[i] = (byte)(i / stride % 37 == 0 ? random.Next(256) : i % stride);
                }

                break;
        }

        return data;
    }

    // X, Y, Z and W of unit vectors, with W ±1 for tangents' handedness; or unit quaternions
    private static float[] MakeUnitVectors(
        int count,
        TestRandom random,
        bool hasHandedness)
    {
        var result = new float[count * 4];
        for (var i = 0; i < count; i++)
        {
            var vector = new Vector4(random.Next(2001) - 1000, random.Next(2001) - 1000, random.Next(2001) - 1000, hasHandedness ? 0 : random.Next(2001) - 1000);
            vector = vector == Vector4.Zero ? Vector4.UnitZ : Vector4.Normalize(vector);
            if (hasHandedness)
            {
                vector.W = i % 2 == 0 ? 1 : -1;
            }

            vector.CopyTo(result, i * 4);
        }

        return result;
    }

    // Meshes as Assetyard would have them, and ones it wouldn't
    private static IEnumerable<(string Name, uint[] Indices, int VertexCount)> MakeMeshes()
    {
        var grid = MakeGrid(60);
        MeshOptimizer.OptimizeVertexCache(grid, 61 * 61);
        yield return ("an optimized grid", grid, 61 * 61);

        var remap = new uint[61 * 61];
        MeshOptimizer.OptimizeVertexFetchRemap(remap, grid, 61 * 61);
        yield return ("an optimized grid with its vertices in order", [.. grid.Select(index => remap[index])], 61 * 61);

        yield return ("a grid as it was made", MakeGrid(60), 61 * 61);
        yield return ("one triangle", [0, 1, 2], 3);
        yield return ("the same triangle again and again", [.. Enumerable.Repeat<uint[]>([7, 3, 9], 50).SelectMany(triangle => triangle)], 10);

        var random = new TestRandom(6);
        yield return ("random triangles", [.. Enumerable.Range(0, 3000).Select(_ => (uint)random.Next(1000))], 1000);
        yield return ("random triangles of many vertices", [.. Enumerable.Range(0, 3000).Select(_ => (uint)random.Next(200_000))], 200_000);
        yield return ("a grid's triangles over far apart vertices", [.. MakeGrid(20).Select(index => index * 1000)], (21 * 21 * 1000) + 1);
    }

    // Two triangles for each square of a grid
    private static uint[] MakeGrid(int size)
    {
        var indices = new List<uint>();
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var corner = (uint)((y * (size + 1)) + x);
                var next = corner + (uint)size + 1;
                indices.AddRange([corner, corner + 1, next, corner + 1, next + 1, next]);
            }
        }

        return [.. indices];
    }

    private static uint[] ReadIndices(byte[] bytes, int stride)
    {
        var result = new uint[bytes.Length / stride];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = stride == 2 ? BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i * 2)) : BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i * 4));
        }

        return result;
    }
}
