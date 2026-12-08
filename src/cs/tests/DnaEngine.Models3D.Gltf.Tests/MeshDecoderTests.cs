// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

/// <summary>
///     Decompressing the buffer views of KHR_meshopt_compression: the examples in its specification, and small streams made by hand from
///     it. That the decoder decompresses all that meshoptimizer compresses is tested in Assetyard's tests, which have meshoptimizer.
/// </summary>
public sealed class MeshDecoderTests
{
    // The deltas of the specification's example of 4-bit groups, after the zigzag encoding is undone
    private static readonly sbyte[] ExampleDeltas = [-1, -4, -3, 26, -91, 0, -6, 6, -4, -4, 5, -5, 1, -1, 0, 0];

    [Fact]
    public void DecodesTheSpecificationsExampleOfDeltas()
    {
        // 16 elements of 4 bytes: the first byte of each has the example's deltas, from 0, and the other bytes are 0
        byte[] example = [0x17, 0x5f, 0xf0, 0xbc, 0x77, 0xa9, 0x21, 0x00, 0x34, 0xb5];
        var expected = new byte[16 * 4];
        var value = (byte)0;
        for (var i = 0; i < 16; i++)
        {
            value = (byte)(value + ExampleDeltas[i]);
            expected[i * 4] = value;
        }

        // Version 0: the group's 2 header bits say 4 bits, and the other bytes' say 0; the tail is padded to 32 bytes
        byte[] version0 = [0xa0, 0b10, .. example, 0, 0, 0, .. new byte[28], 0, 0, 0, 0];
        Assert.Equal(expected, Decode(version0, 16, 4, "ATTRIBUTES", "NONE"));

        // Version 1: the first byte's control mode is 0, where 3 says 4 bits, and the others' 2, all 0; the tail has the channel's mode,
        // byte deltas, and is padded to 24 bytes
        byte[] version1 = [0xa1, 0b10_10_10_00, 0b11, .. example, .. new byte[19], 0, 0, 0, 0, 0];
        Assert.Equal(expected, Decode(version1, 16, 4, "ATTRIBUTES", "NONE"));
    }

    [Fact]
    public void DecodesRotatedXorDeltas()
    {
        // Each byte literal, and the channel's mode 2 with a rotation of 4: the encoder rotated the XOR of each element and the one before
        // it 4 bits to the left. 0x10000000 rotated is 1, and 0x10000000 XOR 0x10000001 rotated is 0x10
        byte[] stream = [0xa1, 0xff, 0x01, 0x10, 0, 0, 0, 0, 0, 0, .. new byte[19], 0, 0, 0, 0, 0x42];
        var elements = Decode(stream, 2, 4, "ATTRIBUTES", "NONE");
        Assert.Equal([0x10000000u, 0x10000001u], [BinaryPrimitives.ReadUInt32LittleEndian(elements), BinaryPrimitives.ReadUInt32LittleEndian(elements.AsSpan(4))]);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void DecodesTriangles(int stride)
    {
        // A triangle of three new vertices, from the table, whose first entry is 0x00; and one that shares its last edge and a new vertex
        byte[] fromTable = [0xe1, 0xf0, 0x00, .. new byte[16]];
        Assert.Equal([0u, 1, 2, 0, 2, 3], ReadIndices(Decode(fromTable, 6, stride, "TRIANGLES", "NONE"), stride));

        // The same, with the first triangle's byte after the codes: 0x00 starts the new vertices from 0 again
        byte[] explicitly = [0xe1, 0xfe, 0x00, 0x00, .. new byte[16]];
        Assert.Equal([0u, 1, 2, 0, 2, 3], ReadIndices(Decode(explicitly, 6, stride, "TRIANGLES", "NONE"), stride));
    }

    [Fact]
    public void DecodesIndicesWithTheSpecificationsVariableLengthIntegers()
    {
        // 0x7f and 0x81 0x04, which are 0x7f and 0x201: both from the second baseline, which is 0. 0x7f is a delta of -32, and 0x201 of 128
        byte[] stream = [0xd1, 0x7f, 0x81, 0x04, 0, 0, 0, 0];
        Assert.Equal([0xffffffe0u, 96], ReadIndices(Decode(stream, 2, 4, "INDICES", "NONE"), 4));
        Assert.Equal([0xffe0u, 96], ReadIndices(Decode(stream, 2, 2, "INDICES", "NONE"), 2));

        // More than 5 bytes is more than 32 bits
        byte[] tooLong = [0xd1, 0x80, 0x80, 0x80, 0x80, 0x80, 0x00, 0, 0, 0, 0];
        Assert.Throws<InvalidDataException>(() => Decode(tooLong, 1, 4, "INDICES", "NONE"));
    }

    [Fact]
    public void DecodesTheExponentialFilterExactly()
    {
        // An exponent in the top 8 bits, and a mantissa in the other 24, both with their sign
        uint[] filtered = [0xfe000003, 0x03ffffff, 0, 0x7f000001, 0x81000001, 0x007fffff];
        float[] expected = [0.75f, -8, 0, float.ScaleB(1, 127), float.ScaleB(1, -127), 8388607];
        var decoded = Decode(MakeLiteralStream(ToBytes(filtered), 4), filtered.Length, 4, "ATTRIBUTES", "EXPONENTIAL");
        Assert.Equal(expected, Enumerable.Range(0, expected.Length).Select(i => BinaryPrimitives.ReadSingleLittleEndian(decoded.AsSpan(i * 4))));
    }

    [Fact]
    public void DecodesTheOtherFilters()
    {
        // Unit vectors of 8 bits: forward, right, and back, which is in a corner of the octahedron that's folded over. W stays as it is
        byte[] vectors = [0, 0, 127, 55, 127, 0, 127, 1, 127, 127, 127, 2];
        sbyte[] expectedVectors = [0, 0, 127, 55, 127, 0, 0, 1, 0, 0, -127, 2];
        AssertClose(expectedVectors, [.. Decode(MakeLiteralStream(vectors, 4), 3, 4, "ATTRIBUTES", "OCTAHEDRAL").Select(item => (sbyte)item)]);

        // Quaternions of 16 bits: none, and a quarter turn around X. The last component's lowest 2 bits say which is the largest, which
        // isn't stored, and the others its scale
        short[] quaternions = [0, 0, 0, 0x7fff, 0x7fff, 0, 0, 0x7fff];
        short[] expectedQuaternions = [0, 0, 0, 32767, 23170, 0, 0, 23170];
        var decoded = Decode(MakeLiteralStream(ToBytes(quaternions), 8), 2, 8, "ATTRIBUTES", "QUATERNION");
        AssertClose(expectedQuaternions, [.. Enumerable.Range(0, 8).Select(i => BinaryPrimitives.ReadInt16LittleEndian(decoded.AsSpan(i * 2)))]);

        // Colors of 8 bits, and of 6, which alpha's highest bit says: grays, brightness without hue
        byte[] colors = [200, 0, 0, 0xff, 63, 0, 0, 0x3f, 21, 0, 0, 0x3f];
        byte[] expectedColors = [200, 200, 200, 255, 255, 255, 255, 255, 85, 85, 85, 255];
        AssertClose(expectedColors, Decode(MakeLiteralStream(colors, 4), 3, 4, "ATTRIBUTES", "COLOR"));
    }

    [Fact]
    public void RefusesWhatTheSpecificationDoesnt()
    {
        byte[] elements = [1, 2, 3, 4];
        var stream = MakeLiteralStream(elements, 4);
        Assert.Equal(elements, Decode(stream, 1, 4, "ATTRIBUTES", "NONE"));

        // A version that isn't there yet, a channel mode that isn't, and a rotation of byte deltas
        Assert.Throws<InvalidDataException>(() => Decode([0xa2, .. stream[1..]], 1, 4, "ATTRIBUTES", "NONE"));
        Assert.Throws<InvalidDataException>(() => Decode([.. stream[..^1], 3], 1, 4, "ATTRIBUTES", "NONE"));
        Assert.Throws<InvalidDataException>(() => Decode([.. stream[..^1], 0x10], 1, 4, "ATTRIBUTES", "NONE"));

        // A triangle with an edge from before the first
        Assert.Throws<InvalidDataException>(() => Decode([0xe1, 0x10, .. new byte[16]], 3, 4, "TRIANGLES", "NONE"));

        // Filters only for attributes, of the sizes that they have
        Assert.Throws<InvalidDataException>(() => Decode(stream, 1, 4, "ATTRIBUTES", "QUATERNION"));
        Assert.Throws<InvalidDataException>(() => Decode([0xd1, 0, 0, 0, 0, 0], 1, 4, "INDICES", "EXPONENTIAL"));
    }

    private static byte[] Decode(
        byte[] stream,
        int count,
        int stride,
        string mode,
        string filter)
    {
        var destination = new byte[count * stride];
        MeshDecoder.Decode(stream, destination, count, stride, mode, filter);
        return destination;
    }

    // A stream of version 1 with elements as they are: each byte literal, and each 4 bytes the XOR of the element and the one before,
    // without a rotation. Up to 256 elements, which are one block
    private static byte[] MakeLiteralStream(byte[] elements, int stride)
    {
        var count = elements.Length / stride;
        var channels = stride / 4;
        var stream = new List<byte> { 0xa1 };
        stream.AddRange(Enumerable.Repeat((byte)0xff, channels));
        for (var i = 0; i < stride; i++)
        {
            for (var element = 0; element < count; element++)
            {
                var previous = element == 0 ? 0 : elements[((element - 1) * stride) + i];
                stream.Add((byte)(elements[(element * stride) + i] ^ previous));
            }
        }

        // The tail: padding to 24 bytes, the element before the first, and the channels' modes
        var tailSize = stride + channels;
        stream.AddRange(new byte[Math.Max(tailSize, 24) - tailSize]);
        stream.AddRange(new byte[stride]);
        stream.AddRange(Enumerable.Repeat((byte)2, channels));
        return [.. stream];
    }

    private static uint[] ReadIndices(byte[] bytes, int stride)
    {
        return [.. Enumerable.Range(0, bytes.Length / stride).Select(i => stride == 2 ? BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i * 2)) : BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i * 4)))];
    }

    private static byte[] ToBytes<T>(T[] values)
        where T : unmanaged
    {
        return MemoryMarshal.AsBytes(values.AsSpan()).ToArray();
    }

    // The specification lets filters be off by 1 in the last place
    private static void AssertClose<T>(T[] expected, T[] actual)
        where T : INumber<T>
    {
        Assert.Equal(expected.Length, actual.Length);
        Assert.All(expected.Zip(actual), pair => Assert.True(T.Abs(pair.First - pair.Second) <= T.One, $"Expected {pair.First}, got {pair.Second}"));
    }
}
