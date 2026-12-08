// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     Decompresses buffer views of the glTF extensions
///     <see href="https://github.com/KhronosGroup/glTF/blob/main/extensions/2.0/Khronos/KHR_meshopt_compression/README.md">KHR_meshopt_compression</see>,
///     which Assetyard compresses meshes and animations with, and EXT_meshopt_compression, the same with fewer options. Written from their
///     specifications: the modes in appendix A, and the filters in appendix B. The data can be anything: a mistake throws
///     <see cref="InvalidDataException" />, and never reads or writes outside of the spans.
/// </summary>
internal static class MeshDecoder
{
    /// <summary>
    ///     The extension.
    /// </summary>
    public const string Extension = "KHR_meshopt_compression";

    /// <summary>
    ///     The extension that it comes from, which has the same buffer views.
    /// </summary>
    public const string OlderExtension = "EXT_meshopt_compression";

    private const int GroupSize = 16;
    private const int FifoSize = 16;

    /// <summary>
    ///     Decompresses a buffer view.
    /// </summary>
    /// <param name="source">The compressed bytes.</param>
    /// <param name="destination">Where to decompress them to: <paramref name="count" /> times <paramref name="stride" /> bytes.</param>
    /// <param name="count">The number of elements.</param>
    /// <param name="stride">The size of each element.</param>
    /// <param name="mode">How they're compressed: ATTRIBUTES, TRIANGLES or INDICES.</param>
    /// <param name="filter">What to do with them after: NONE, OCTAHEDRAL, QUATERNION, EXPONENTIAL or COLOR.</param>
    /// <exception cref="InvalidDataException">They can't be decompressed.</exception>
    public static void Decode(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        int count,
        int stride,
        string mode,
        string filter)
    {
        if (count < 0 || destination.Length != (long)count * stride)
        {
            throw Damaged("its size");
        }

        switch (mode)
        {
            case "ATTRIBUTES" when stride is >= 4 and <= 256 && stride % 4 == 0:
                DecodeAttributes(source, destination, count, stride);
                break;
            case "TRIANGLES" when stride is 2 or 4 && count % 3 == 0 && filter == "NONE":
                DecodeTriangles(source, destination, count, stride);
                break;
            case "INDICES" when stride is 2 or 4 && filter == "NONE":
                DecodeIndices(source, destination, count, stride);
                break;
            default:
                throw Damaged($"mode {mode} with {stride} bytes for each element");
        }

        switch (filter)
        {
            case "NONE":
                break;
            case "OCTAHEDRAL" when stride is 4 or 8:
                DecodeOctahedral(destination, stride);
                break;
            case "QUATERNION" when stride == 8:
                DecodeQuaternions(destination);
                break;
            case "EXPONENTIAL":
                DecodeExponential(destination);
                break;
            case "COLOR" when stride is 4 or 8:
                DecodeColors(destination, stride);
                break;
            default:
                throw Damaged($"filter {filter} with {stride} bytes for each element");
        }
    }

    // Mode 0: deltas from the element before, of each byte, in blocks of elements, and in groups of 16 in each. The tail has the element
    // before the first, and in version 1, how each channel of 4 bytes is a delta
    private static void DecodeAttributes(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        int count,
        int stride)
    {
        var version = source.IsEmpty ? -1 : source[0] switch
        {
            0xa0 => 0,
            0xa1 => 1,
            _ => -1
        };
        if (version < 0)
        {
            throw Damaged("its header");
        }

        var channelCount = stride / 4;
        var tailBlockSize = stride + (version == 1 ? channelCount : 0);
        var tailSize = Math.Max(tailBlockSize, version == 1 ? 24 : 32);
        if (source.Length < 1 + tailSize)
        {
            throw Damaged("its length");
        }

        var tail = source[^tailBlockSize..];
        var channelModes = version == 1 ? tail[stride..] : [];
        foreach (var channelMode in channelModes)
        {
            // Byte and 2-byte deltas have no rotation
            if ((channelMode & 0xf) > 2 || ((channelMode & 0xf) < 2 && channelMode >> 4 != 0))
            {
                throw Damaged("a channel's mode");
            }
        }

        var data = source[1..^tailSize];
        var position = 0;
        var maximumBlockElements = Math.Min((8192 / stride) & ~(GroupSize - 1), 256);
        var deltas = new byte[stride * maximumBlockElements];
        Span<byte> previous = stackalloc byte[256];
        tail[..stride].CopyTo(previous);
        for (var first = 0; first < count; first += maximumBlockElements)
        {
            var blockElements = Math.Min(count - first, maximumBlockElements);
            var groupCount = (blockElements + GroupSize - 1) / GroupSize;
            var control = version == 1 ? Read(data, ref position, channelCount) : [];
            for (var i = 0; i < stride; i++)
            {
                var byteDeltas = deltas.AsSpan(i * maximumBlockElements, groupCount * GroupSize);
                var controlMode = version == 1 ? (control[i / 4] >> (i % 4 * 2)) & 3 : -1;
                DecodeByteDeltas(data, ref position, byteDeltas, blockElements, controlMode);
            }

            for (var element = 0; element < blockElements; element++)
            {
                var output = destination.Slice((first + element) * stride, stride);
                for (var channel = 0; channel < channelCount; channel++)
                {
                    var channelMode = version == 1 ? channelModes[channel] : 0;
                    DecodeChannel(output, previous, deltas.AsSpan(element), maximumBlockElements, channel * 4, channelMode);
                }

                output.CopyTo(previous);
            }
        }

        if (position != data.Length)
        {
            throw Damaged("its length");
        }
    }

    // A channel of 4 bytes of an element, from its deltas and the element before: 4 byte deltas, 2 deltas of 2 bytes, or a rotated XOR of
    // 4 bytes. The deltas of each byte are maximumBlockElements apart
    private static void DecodeChannel(
        Span<byte> output,
        ReadOnlySpan<byte> previous,
        ReadOnlySpan<byte> deltas,
        int maximumBlockElements,
        int start,
        int channelMode)
    {
        if ((channelMode & 0xf) == 0)
        {
            for (var i = start; i < start + 4; i++)
            {
                output[i] = (byte)(previous[i] + UnZigzag(deltas[i * maximumBlockElements]));
            }
        }
        else if ((channelMode & 0xf) == 1)
        {
            for (var i = start; i < start + 4; i += 2)
            {
                var delta = (ushort)(deltas[i * maximumBlockElements] | (deltas[(i + 1) * maximumBlockElements] << 8));
                var value = (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(previous[i..]) + UnZigzag(delta));
                BinaryPrimitives.WriteUInt16LittleEndian(output[i..], value);
            }
        }
        else
        {
            var delta = (uint)(deltas[start * maximumBlockElements] |
                               (deltas[(start + 1) * maximumBlockElements] << 8) |
                               (deltas[(start + 2) * maximumBlockElements] << 16) |
                               (deltas[(start + 3) * maximumBlockElements] << 24));
            // The encoder rotated the XOR left, so it's rotated back
            var rotation = channelMode >> 4;
            var value = BinaryPrimitives.ReadUInt32LittleEndian(previous[start..]) ^ Rotate(delta, (32 - rotation) & 31);
            BinaryPrimitives.WriteUInt32LittleEndian(output[start..], value);
        }
    }

    // The deltas of one byte of the elements of a block, in whole groups. Version 0 has no control mode (-1)
    private static void DecodeByteDeltas(
        ReadOnlySpan<byte> data,
        ref int position,
        Span<byte> deltas,
        int blockElements,
        int controlMode)
    {
        switch (controlMode)
        {
            case 2:
                deltas.Clear();
                return;
            case 3:
                // Only the block's elements, without the rest of its last group
                deltas.Clear();
                Read(data, ref position, blockElements).CopyTo(deltas);
                return;
        }

        var groupCount = deltas.Length / GroupSize;
        var header = Read(data, ref position, (groupCount + 3) / 4);
        for (var group = 0; group < groupCount; group++)
        {
            var headerBits = (header[group / 4] >> (group % 4 * 2)) & 3;
            var bits = controlMode switch
            {
                0 => headerBits == 0 ? 0 : 1 << (headerBits - 1),
                1 => 1 << headerBits,
                _ => headerBits == 0 ? 0 : 1 << headerBits
            };
            DecodeGroup(data, ref position, deltas.Slice(group * GroupSize, GroupSize), bits);
        }
    }

    // 16 deltas of 0, 1, 2, 4 or 8 bits each. One with all bits set stands for the next whole byte after them
    private static void DecodeGroup(
        ReadOnlySpan<byte> data,
        ref int position,
        Span<byte> group,
        int bits)
    {
        if (bits == 0)
        {
            group.Clear();
            return;
        }

        if (bits == 8)
        {
            Read(data, ref position, GroupSize).CopyTo(group);
            return;
        }

        var packed = Read(data, ref position, GroupSize * bits / 8);
        var sentinel = (1 << bits) - 1;
        var perByte = 8 / bits;
        for (var i = 0; i < GroupSize; i++)
        {
            // 1 bit from the least significant; 2 and 4 bits from the most
            var shift = bits == 1 ? i % 8 : 8 - (bits * ((i % perByte) + 1));
            var value = (packed[i / perByte] >> shift) & sentinel;
            group[i] = value == sentinel ? Read(data, ref position, 1)[0] : (byte)value;
        }
    }

    // Mode 1: each triangle in a byte, mostly, which says which edge and vertex it shares with those before, as it often does
    private static void DecodeTriangles(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        int count,
        int stride)
    {
        var triangleCount = count / 3;
        if (source.Length < 1 + triangleCount + 16 || source[0] != 0xe1)
        {
            throw Damaged("its header or length");
        }

        var codes = source.Slice(1, triangleCount);
        var codeAux = source[^16..];
        var data = source[(1 + triangleCount)..^16];
        var position = 0;
        var state = new TriangleState();
        for (var triangle = 0; triangle < triangleCount; triangle++)
        {
            var code = codes[triangle];
            var high = code >> 4;
            var low = code & 0xf;
            uint a;
            uint b;
            uint c;
            if (high < 0xf)
            {
                // An edge from before, and a vertex
                (a, b) = state.GetEdge(high);
                switch (low)
                {
                    case 0:
                        c = state.Next++;
                        state.PushVertex(c);
                        break;
                    case < 0xd:
                        c = state.GetVertex(low);
                        break;
                    case 0xd or 0xe:
                        c = low == 0xd ? state.Last - 1 : state.Last + 1;
                        state.Last = c;
                        state.PushVertex(c);
                        break;
                    default:
                        c = ReadIndex(data, ref position, ref state.Last);
                        state.PushVertex(c);
                        break;
                }

                state.PushEdge(c, b);
                state.PushEdge(a, c);
            }
            else
            {
                // Three vertices: the next, ones from before or new ones, from a table, or after the code
                var isTable = low < 0xe;
                var extra = isTable ? codeAux[low] : Read(data, ref position, 1)[0];
                var (z, w) = (extra >> 4, extra & 0xf);
                if (!isTable && extra == 0)
                {
                    state.Next = 0;
                }

                a = low == 0xf ? ReadIndex(data, ref position, ref state.Last) : state.Next++;
                b = GetTableVertex(z, isTable, data, ref position, ref state);
                c = GetTableVertex(w, isTable, data, ref position, ref state);
                state.PushEdge(b, a);
                state.PushEdge(c, b);
                state.PushEdge(a, c);
                state.PushVertex(a);
                if (z == 0 || (!isTable && z == 0xf))
                {
                    state.PushVertex(b);
                }

                if (w == 0 || (!isTable && w == 0xf))
                {
                    state.PushVertex(c);
                }
            }

            WriteIndex(destination, (triangle * 3) + 0, stride, a);
            WriteIndex(destination, (triangle * 3) + 1, stride, b);
            WriteIndex(destination, (triangle * 3) + 2, stride, c);
        }

        if (position != data.Length)
        {
            throw Damaged("its length");
        }
    }

    // 0 is the next vertex; up to 0xe, one from before; and 0xf, after a code of 0xfe or 0xff, one written out
    private static uint GetTableVertex(
        int value,
        bool isTable,
        ReadOnlySpan<byte> data,
        ref int position,
        ref TriangleState state)
    {
        if (value == 0)
        {
            return state.Next++;
        }

        return value < 0xf || isTable ? state.GetVertex(value - 1) : ReadIndex(data, ref position, ref state.Last);
    }

    // Mode 2: each index as a delta from one of two before
    private static void DecodeIndices(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        int count,
        int stride)
    {
        if (source.Length < 1 + 4 || source[0] != 0xd1)
        {
            throw Damaged("its header or length");
        }

        var data = source[1..^4];
        var position = 0;
        Span<uint> last = [0, 0];
        for (var i = 0; i < count; i++)
        {
            var value = ReadVarInt(data, ref position);
            var baseline = (int)(value & 1);
            var delta = (value & 2) != 0 ? ~(value >> 2) : value >> 2;
            last[baseline] += delta;
            WriteIndex(destination, i, stride, last[baseline]);
        }

        if (position != data.Length)
        {
            throw Damaged("its length");
        }
    }

    // A unit vector: X and Y of an octahedron, which Z says the scale of; and W as it is
    private static void DecodeOctahedral(Span<byte> data, int stride)
    {
        var componentSize = stride / 4;
        var maximum = stride == 4 ? sbyte.MaxValue : short.MaxValue;
        for (var offset = 0; offset < data.Length; offset += stride)
        {
            var element = data.Slice(offset, stride);
            var one = (float)ReadSigned(element, 2, componentSize);
            var direction = new Vector3(ReadSigned(element, 0, componentSize) / one, ReadSigned(element, 1, componentSize) / one, 0);
            direction.Z = 1 - MathF.Abs(direction.X) - MathF.Abs(direction.Y);

            // The other half of the sphere is folded over the first
            var fold = MathF.Min(direction.Z, 0);
            direction.X -= MathF.CopySign(fold, direction.X);
            direction.Y -= MathF.CopySign(fold, direction.Y);

            // In the order of the specification, so the floats round the same
            var length = MathF.Sqrt((direction.X * direction.X) + (direction.Y * direction.Y) + (direction.Z * direction.Z));
            WriteSigned(element, 0, componentSize, ToSigned(direction.X / length, maximum));
            WriteSigned(element, 1, componentSize, ToSigned(direction.Y / length, maximum));
            WriteSigned(element, 2, componentSize, ToSigned(direction.Z / length, maximum));
        }
    }

    // A unit quaternion: three of its components, and which one the largest is, which is positive and follows from them
    private static void DecodeQuaternions(Span<byte> data)
    {
        var range = 1 / MathF.Sqrt(2);
        for (var offset = 0; offset < data.Length; offset += 8)
        {
            var element = data.Slice(offset, 8);
            var last = ReadSigned(element, 3, 2);
            var one = (float)(last | 3);
            var others = new Vector3(ReadSigned(element, 0, 2), ReadSigned(element, 1, 2), ReadSigned(element, 2, 2)) / one * range;
            var largest = MathF.Sqrt(MathF.Max(0, 1 - (others.X * others.X) - (others.Y * others.Y) - (others.Z * others.Z)));
            var largestIndex = last & 3;
            WriteSigned(element, (largestIndex + 1) % 4, 2, ToSigned(others.X, short.MaxValue));
            WriteSigned(element, (largestIndex + 2) % 4, 2, ToSigned(others.Y, short.MaxValue));
            WriteSigned(element, (largestIndex + 3) % 4, 2, ToSigned(others.Z, short.MaxValue));
            WriteSigned(element, largestIndex, 2, ToSigned(largest, short.MaxValue));
        }
    }

    // A float: an exponent in the top 8 bits, and a mantissa in the rest, both signed. Exact, as the specification says
    private static void DecodeExponential(Span<byte> data)
    {
        for (var offset = 0; offset < data.Length; offset += 4)
        {
            var input = BinaryPrimitives.ReadInt32LittleEndian(data[offset..]);
            var exponent = input >> 24;
            var mantissa = (input << 8) >> 8;
            BinaryPrimitives.WriteSingleLittleEndian(data[offset..], float.ScaleB(mantissa, exponent));
        }
    }

    // A color: brightness and hue (YCoCg) in K bits, and alpha in K - 1, whose highest bit says K
    private static void DecodeColors(Span<byte> data, int stride)
    {
        var componentSize = stride / 4;
        var maximum = stride == 4 ? byte.MaxValue : ushort.MaxValue;
        for (var offset = 0; offset < data.Length; offset += stride)
        {
            var element = data.Slice(offset, stride);
            var alphaInput = ReadUnsigned(element, 3, componentSize);
            var scale = (1 << (32 - BitOperations.LeadingZeroCount((uint)alphaInput))) - 1;
            var luma = ReadUnsigned(element, 0, componentSize);
            var orange = ReadSigned(element, 1, componentSize);
            var green = ReadSigned(element, 2, componentSize);
            var red = luma + orange - green;
            var greenOutput = luma + green;
            var blue = luma - orange - green;

            // Alpha has one bit less, which is the lowest repeated
            var alpha = alphaInput & (scale >> 1);
            alpha = (alpha << 1) | (alpha & 1);

            var factor = maximum / (float)scale;
            WriteUnsigned(element, 0, componentSize, ToUnsigned(red * factor, maximum));
            WriteUnsigned(element, 1, componentSize, ToUnsigned(greenOutput * factor, maximum));
            WriteUnsigned(element, 2, componentSize, ToUnsigned(blue * factor, maximum));
            WriteUnsigned(element, 3, componentSize, ToUnsigned(alpha * factor, maximum));
        }
    }

    // An index as a delta from the last one: a variable-length integer, whose lowest bit is the sign
    private static uint ReadIndex(
        ReadOnlySpan<byte> data,
        ref int position,
        ref uint last)
    {
        var value = ReadVarInt(data, ref position);
        var delta = (value & 1) != 0 ? ~(value >> 1) : value >> 1;
        last += delta;
        return last;
    }

    // Unsigned LEB128: 7 bits in each byte, from the lowest, and the highest bit says whether another byte follows, up to 5 bytes
    private static uint ReadVarInt(ReadOnlySpan<byte> data, ref int position)
    {
        var value = 0u;
        for (var i = 0; i < 5; i++)
        {
            var next = Read(data, ref position, 1)[0];
            value |= (uint)(next & 0x7f) << (7 * i);
            if ((next & 0x80) == 0)
            {
                return value;
            }
        }

        throw Damaged("an integer that's too long");
    }

    private static ReadOnlySpan<byte> Read(
        ReadOnlySpan<byte> data,
        ref int position,
        int length)
    {
        if (length > data.Length - position)
        {
            throw Damaged("its length");
        }

        var result = data.Slice(position, length);
        position += length;
        return result;
    }

    private static void WriteIndex(
        Span<byte> destination,
        int index,
        int stride,
        uint value)
    {
        if (stride == 4)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(destination[(index * 4)..], value);
        }
        else
        {
            BinaryPrimitives.WriteUInt16LittleEndian(destination[(index * 2)..], (ushort)value);
        }
    }

    private static byte UnZigzag(byte value)
    {
        return (byte)((value & 1) != 0 ? ~(value >> 1) : value >> 1);
    }

    private static ushort UnZigzag(ushort value)
    {
        return (ushort)((value & 1) != 0 ? ~(value >> 1) : value >> 1);
    }

    private static uint Rotate(uint value, int amount)
    {
        return (value << amount) | (value >> ((32 - amount) & 31));
    }

    private static int ReadSigned(
        ReadOnlySpan<byte> element,
        int component,
        int componentSize)
    {
        return componentSize == 1 ? (sbyte)element[component] : BinaryPrimitives.ReadInt16LittleEndian(element[(component * 2)..]);
    }

    private static int ReadUnsigned(
        ReadOnlySpan<byte> element,
        int component,
        int componentSize)
    {
        return componentSize == 1 ? element[component] : BinaryPrimitives.ReadUInt16LittleEndian(element[(component * 2)..]);
    }

    private static void WriteSigned(
        Span<byte> element,
        int component,
        int componentSize,
        int value)
    {
        if (componentSize == 1)
        {
            element[component] = (byte)(sbyte)value;
        }
        else
        {
            BinaryPrimitives.WriteInt16LittleEndian(element[(component * 2)..], (short)value);
        }
    }

    private static void WriteUnsigned(
        Span<byte> element,
        int component,
        int componentSize,
        int value)
    {
        if (componentSize == 1)
        {
            element[component] = (byte)value;
        }
        else
        {
            BinaryPrimitives.WriteUInt16LittleEndian(element[(component * 2)..], (ushort)value);
        }
    }

    // Rounded half away from zero, as the specification says. Damaged data can give any number, which stays in range
    private static int ToSigned(float value, int maximum)
    {
        var scaled = MathF.Round(value * maximum, MidpointRounding.AwayFromZero);
        return float.IsNaN(scaled) ? 0 : (int)Math.Clamp(scaled, -maximum, maximum);
    }

    private static int ToUnsigned(float value, int maximum)
    {
        var rounded = MathF.Round(value, MidpointRounding.AwayFromZero);
        return float.IsNaN(rounded) ? 0 : (int)Math.Clamp(rounded, 0, maximum);
    }

    private static InvalidDataException Damaged(string what)
    {
        return new InvalidDataException($"The .glb file is damaged: a compressed buffer view is wrong in {what}.");
    }

    // What the triangle decoder remembers: the next new vertex, the last index written out, and the 16 edges and vertices before
    private ref struct TriangleState
    {
        public uint Next;
        public uint Last;
        private EdgeFifo _edges;
        private VertexFifo _vertices;
        private int _edgeCount;
        private int _vertexCount;

        public readonly (uint A, uint B) GetEdge(int age)
        {
            if (age >= Math.Min(_edgeCount, FifoSize))
            {
                throw Damaged("an edge it hasn't had yet");
            }

            var slot = (_edgeCount - 1 - age) & (FifoSize - 1);
            return (_edges[slot * 2], _edges[(slot * 2) + 1]);
        }

        public readonly uint GetVertex(int age)
        {
            if (age >= Math.Min(_vertexCount, FifoSize))
            {
                throw Damaged("a vertex it hasn't had yet");
            }

            return _vertices[(_vertexCount - 1 - age) & (FifoSize - 1)];
        }

        public void PushEdge(uint a, uint b)
        {
            var slot = _edgeCount & (FifoSize - 1);
            _edges[slot * 2] = a;
            _edges[(slot * 2) + 1] = b;
            _edgeCount++;
        }

        public void PushVertex(uint vertex)
        {
            _vertices[_vertexCount & (FifoSize - 1)] = vertex;
            _vertexCount++;
        }
    }

    [InlineArray(FifoSize * 2)]
    private struct EdgeFifo
    {
        private uint _element;
    }

    [InlineArray(FifoSize)]
    private struct VertexFifo
    {
        private uint _element;
    }
}
