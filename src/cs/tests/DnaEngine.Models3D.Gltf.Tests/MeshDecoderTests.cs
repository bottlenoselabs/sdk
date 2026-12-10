// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

public sealed class MeshDecoderTests
{
    private static readonly sbyte[] ExampleDeltas = [-1, -4, -3, 26, -91, 0, -6, 6, -4, -4, 5, -5, 1, -1, 0, 0];

    [Fact]
    public void DecodesTheSpecificationsExampleOfDeltas()
    {
        byte[] example = [0x17, 0x5f, 0xf0, 0xbc, 0x77, 0xa9, 0x21, 0x00, 0x34, 0xb5];
        var expected = new byte[16 * 4];
        var value = (byte)0;
        for (var i = 0; i < 16; i++)
        {
            value = (byte)(value + ExampleDeltas[i]);
            expected[i * 4] = value;
        }

        byte[] version0 = [0xa0, 0b10, .. example, 0, 0, 0, .. new byte[28], 0, 0, 0, 0];
        Assert.Equal(expected, Decode(version0, 16, 4, "ATTRIBUTES", "NONE"));

        byte[] version1 = [0xa1, 0b10_10_10_00, 0b11, .. example, .. new byte[19], 0, 0, 0, 0, 0];
        Assert.Equal(expected, Decode(version1, 16, 4, "ATTRIBUTES", "NONE"));
    }

    [Fact]
    public void DecodesRotatedXorDeltas()
    {
        byte[] stream = [0xa1, 0xff, 0x01, 0x10, 0, 0, 0, 0, 0, 0, .. new byte[19], 0, 0, 0, 0, 0x42];
        var elements = Decode(stream, 2, 4, "ATTRIBUTES", "NONE");
        Assert.Equal([0x10000000u, 0x10000001u], [BinaryPrimitives.ReadUInt32LittleEndian(elements), BinaryPrimitives.ReadUInt32LittleEndian(elements.AsSpan(4))]);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void DecodesTriangles(int stride)
    {
        byte[] fromTable = [0xe1, 0xf0, 0x00, .. new byte[16]];
        Assert.Equal([0u, 1, 2, 0, 2, 3], ReadIndices(Decode(fromTable, 6, stride, "TRIANGLES", "NONE"), stride));

        byte[] explicitly = [0xe1, 0xfe, 0x00, 0x00, .. new byte[16]];
        Assert.Equal([0u, 1, 2, 0, 2, 3], ReadIndices(Decode(explicitly, 6, stride, "TRIANGLES", "NONE"), stride));
    }

    [Fact]
    public void DecodesIndicesWithTheSpecificationsVariableLengthIntegers()
    {
        byte[] stream = [0xd1, 0x7f, 0x81, 0x04, 0, 0, 0, 0];
        Assert.Equal([0xffffffe0u, 96], ReadIndices(Decode(stream, 2, 4, "INDICES", "NONE"), 4));
        Assert.Equal([0xffe0u, 96], ReadIndices(Decode(stream, 2, 2, "INDICES", "NONE"), 2));

        byte[] tooLong = [0xd1, 0x80, 0x80, 0x80, 0x80, 0x80, 0x00, 0, 0, 0, 0];
        AssertDamaged(tooLong, 1, 4, "INDICES", "NONE");
    }

    [Fact]
    public void DecodesTheExponentialFilterExactly()
    {
        uint[] filtered = [0xfe000003, 0x03ffffff, 0, 0x7f000001, 0x81000001, 0x007fffff];
        float[] expected = [0.75f, -8, 0, float.ScaleB(1, 127), float.ScaleB(1, -127), 8388607];
        var decoded = Decode(MakeLiteralStream(ToBytes(filtered), 4), filtered.Length, 4, "ATTRIBUTES", "EXPONENTIAL");
        Assert.Equal(expected, Enumerable.Range(0, expected.Length).Select(i => BinaryPrimitives.ReadSingleLittleEndian(decoded.AsSpan(i * 4))));
    }

    [Fact]
    public void DecodesTheOtherFilters()
    {
        byte[] vectors = [0, 0, 127, 55, 127, 0, 127, 1, 127, 127, 127, 2];
        sbyte[] expectedVectors = [0, 0, 127, 55, 127, 0, 0, 1, 0, 0, -127, 2];
        AssertClose(expectedVectors, [.. Decode(MakeLiteralStream(vectors, 4), 3, 4, "ATTRIBUTES", "OCTAHEDRAL").Select(item => (sbyte)item)]);

        short[] quaternions = [0, 0, 0, 0x7fff, 0x7fff, 0, 0, 0x7fff];
        short[] expectedQuaternions = [0, 0, 0, 32767, 23170, 0, 0, 23170];
        var decoded = Decode(MakeLiteralStream(ToBytes(quaternions), 8), 2, 8, "ATTRIBUTES", "QUATERNION");
        AssertClose(expectedQuaternions, [.. Enumerable.Range(0, 8).Select(i => BinaryPrimitives.ReadInt16LittleEndian(decoded.AsSpan(i * 2)))]);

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

        AssertDamaged([0xa2, .. stream[1..]], 1, 4, "ATTRIBUTES", "NONE");
        AssertDamaged([.. stream[..^1], 3], 1, 4, "ATTRIBUTES", "NONE");
        AssertDamaged([.. stream[..^1], 0x10], 1, 4, "ATTRIBUTES", "NONE");

        AssertDamaged([0xe1, 0x10, .. new byte[16]], 3, 4, "TRIANGLES", "NONE");

        AssertDamaged(stream, 1, 4, "ATTRIBUTES", "QUATERNION");
        AssertDamaged([0xd1, 0, 0, 0, 0, 0], 1, 4, "INDICES", "EXPONENTIAL");
    }

    private static byte[] Decode(
        byte[] stream,
        int count,
        int stride,
        string mode,
        string filter)
    {
        var destination = new byte[count * stride];
        Assert.True(MeshDecoder.TryDecode(stream, destination, count, stride, mode, filter, out var error), error);
        return destination;
    }

    private static void AssertDamaged(
        byte[] stream,
        int count,
        int stride,
        string mode,
        string filter)
    {
        Assert.False(MeshDecoder.TryDecode(stream, new byte[count * stride], count, stride, mode, filter, out var error));
        Assert.Contains("is damaged", error, StringComparison.Ordinal);
    }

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

    private static void AssertClose<T>(T[] expected, T[] actual)
        where T : INumber<T>
    {
        Assert.Equal(expected.Length, actual.Length);
        Assert.All(expected.Zip(actual), pair => Assert.True(T.Abs(pair.First - pair.Second) <= T.One, $"Expected {pair.First}, got {pair.Second}"));
    }
}
