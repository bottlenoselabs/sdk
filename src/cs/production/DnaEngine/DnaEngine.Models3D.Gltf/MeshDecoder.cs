// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal static class MeshDecoder
{
    public const string Extension = "KHR_meshopt_compression";

    public const string OlderExtension = "EXT_meshopt_compression";

    private const int GroupSize = 16;
    private const int FifoSize = 16;
    private const int LongestRead = 256;

    private static readonly byte[] Zeros = new byte[LongestRead];

    public static bool TryDecode(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        int count,
        int stride,
        string mode,
        string filter,
        [NotNullWhen(false)] out string? error)
    {
        if (count < 0 || destination.Length != (long)count * stride)
        {
            error = Damaged("its size");
            return false;
        }

        string? wrong;
        switch (mode)
        {
            case "ATTRIBUTES" when stride is >= 4 and <= 256 && stride % 4 == 0:
                wrong = DecodeAttributes(source, destination, count, stride);
                break;
            case "TRIANGLES" when stride is 2 or 4 && count % 3 == 0 && filter == "NONE":
                wrong = DecodeTriangles(source, destination, count, stride);
                break;
            case "INDICES" when stride is 2 or 4 && filter == "NONE":
                wrong = DecodeIndices(source, destination, count, stride);
                break;
            default:
                wrong = $"mode {mode} with {stride} bytes for each element";
                break;
        }

        if (wrong != null)
        {
            error = Damaged(wrong);
            return false;
        }

        error = null;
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
                error = Damaged($"filter {filter} with {stride} bytes for each element");
                break;
        }

        return error == null;
    }

    private static string? DecodeAttributes(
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
            return "its header";
        }

        var channelCount = stride / 4;
        var tailBlockSize = stride + (version == 1 ? channelCount : 0);
        var tailSize = Math.Max(tailBlockSize, version == 1 ? 24 : 32);
        if (source.Length < 1 + tailSize)
        {
            return "its length";
        }

        var tail = source[^tailBlockSize..];
        var channelModes = version == 1 ? tail[stride..] : [];
        foreach (var channelMode in channelModes)
        {
            if ((channelMode & 0xf) > 2 || ((channelMode & 0xf) < 2 && channelMode >> 4 != 0))
            {
                return "a channel's mode";
            }
        }

        var input = new Input(source[1..^tailSize]);
        var maximumBlockElements = Math.Min((8192 / stride) & ~(GroupSize - 1), 256);
        var deltas = new byte[stride * maximumBlockElements];
        Span<byte> previous = stackalloc byte[256];
        tail[..stride].CopyTo(previous);
        for (var first = 0; first < count && input.Error == null; first += maximumBlockElements)
        {
            var blockElements = Math.Min(count - first, maximumBlockElements);
            var groupCount = (blockElements + GroupSize - 1) / GroupSize;
            var control = version == 1 ? input.Read(channelCount) : [];
            for (var i = 0; i < stride; i++)
            {
                var byteDeltas = deltas.AsSpan(i * maximumBlockElements, groupCount * GroupSize);
                var controlMode = version == 1 ? (control[i / 4] >> (i % 4 * 2)) & 3 : -1;
                DecodeByteDeltas(ref input, byteDeltas, blockElements, controlMode);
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

        return input.End();
    }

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
            var rotation = channelMode >> 4;
            var value = BinaryPrimitives.ReadUInt32LittleEndian(previous[start..]) ^ Rotate(delta, (32 - rotation) & 31);
            BinaryPrimitives.WriteUInt32LittleEndian(output[start..], value);
        }
    }

    private static void DecodeByteDeltas(
        ref Input input,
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
                deltas.Clear();
                input.Read(blockElements).CopyTo(deltas);
                return;
        }

        var groupCount = deltas.Length / GroupSize;
        var header = input.Read((groupCount + 3) / 4);
        for (var group = 0; group < groupCount; group++)
        {
            var headerBits = (header[group / 4] >> (group % 4 * 2)) & 3;
            var bits = controlMode switch
            {
                0 => headerBits == 0 ? 0 : 1 << (headerBits - 1),
                1 => 1 << headerBits,
                _ => headerBits == 0 ? 0 : 1 << headerBits
            };
            DecodeGroup(ref input, deltas.Slice(group * GroupSize, GroupSize), bits);
        }
    }

    private static void DecodeGroup(
        ref Input input,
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
            input.Read(GroupSize).CopyTo(group);
            return;
        }

        var packed = input.Read(GroupSize * bits / 8);
        var sentinel = (1 << bits) - 1;
        var perByte = 8 / bits;
        for (var i = 0; i < GroupSize; i++)
        {
            var shift = bits == 1 ? i % 8 : 8 - (bits * ((i % perByte) + 1));
            var value = (packed[i / perByte] >> shift) & sentinel;
            group[i] = value == sentinel ? input.Read(1)[0] : (byte)value;
        }
    }

    private static string? DecodeTriangles(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        int count,
        int stride)
    {
        var triangleCount = count / 3;
        if (source.Length < 1 + triangleCount + 16 || source[0] != 0xe1)
        {
            return "its header or length";
        }

        var codes = source.Slice(1, triangleCount);
        var codeAux = source[^16..];
        var input = new Input(source[(1 + triangleCount)..^16]);
        var state = new TriangleState();
        for (var triangle = 0; triangle < triangleCount && input.Error == null; triangle++)
        {
            var code = codes[triangle];
            var high = code >> 4;
            var low = code & 0xf;
            uint a;
            uint b;
            uint c;
            if (high < 0xf)
            {
                (a, b) = state.GetEdge(high, ref input);
                switch (low)
                {
                    case 0:
                        c = state.Next++;
                        state.PushVertex(c);
                        break;
                    case < 0xd:
                        c = state.GetVertex(low, ref input);
                        break;
                    case 0xd or 0xe:
                        c = low == 0xd ? state.Last - 1 : state.Last + 1;
                        state.Last = c;
                        state.PushVertex(c);
                        break;
                    default:
                        c = ReadIndex(ref input, ref state.Last);
                        state.PushVertex(c);
                        break;
                }

                state.PushEdge(c, b);
                state.PushEdge(a, c);
            }
            else
            {
                var isTable = low < 0xe;
                var extra = isTable ? codeAux[low] : input.Read(1)[0];
                var (z, w) = (extra >> 4, extra & 0xf);
                if (!isTable && extra == 0)
                {
                    state.Next = 0;
                }

                a = low == 0xf ? ReadIndex(ref input, ref state.Last) : state.Next++;
                b = GetTableVertex(z, isTable, ref input, ref state);
                c = GetTableVertex(w, isTable, ref input, ref state);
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

        return input.End();
    }

    private static uint GetTableVertex(
        int value,
        bool isTable,
        ref Input input,
        ref TriangleState state)
    {
        if (value == 0)
        {
            return state.Next++;
        }

        return value < 0xf || isTable ? state.GetVertex(value - 1, ref input) : ReadIndex(ref input, ref state.Last);
    }

    private static string? DecodeIndices(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        int count,
        int stride)
    {
        if (source.Length < 1 + 4 || source[0] != 0xd1)
        {
            return "its header or length";
        }

        var input = new Input(source[1..^4]);
        Span<uint> last = [0, 0];
        for (var i = 0; i < count && input.Error == null; i++)
        {
            var value = input.ReadVarInt();
            var baseline = (int)(value & 1);
            var delta = (value & 2) != 0 ? ~(value >> 2) : value >> 2;
            last[baseline] += delta;
            WriteIndex(destination, i, stride, last[baseline]);
        }

        return input.End();
    }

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

            var fold = MathF.Min(direction.Z, 0);
            direction.X -= MathF.CopySign(fold, direction.X);
            direction.Y -= MathF.CopySign(fold, direction.Y);

            var length = MathF.Sqrt((direction.X * direction.X) + (direction.Y * direction.Y) + (direction.Z * direction.Z));
            WriteSigned(element, 0, componentSize, ToSigned(direction.X / length, maximum));
            WriteSigned(element, 1, componentSize, ToSigned(direction.Y / length, maximum));
            WriteSigned(element, 2, componentSize, ToSigned(direction.Z / length, maximum));
        }
    }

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

            var alpha = alphaInput & (scale >> 1);
            alpha = (alpha << 1) | (alpha & 1);

            var factor = maximum / (float)scale;
            WriteUnsigned(element, 0, componentSize, ToUnsigned(red * factor, maximum));
            WriteUnsigned(element, 1, componentSize, ToUnsigned(greenOutput * factor, maximum));
            WriteUnsigned(element, 2, componentSize, ToUnsigned(blue * factor, maximum));
            WriteUnsigned(element, 3, componentSize, ToUnsigned(alpha * factor, maximum));
        }
    }

    private static uint ReadIndex(ref Input input, ref uint last)
    {
        var value = input.ReadVarInt();
        var delta = (value & 1) != 0 ? ~(value >> 1) : value >> 1;
        last += delta;
        return last;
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

    private static string Damaged(string what)
    {
        return $"The .glb file is damaged: a compressed buffer view is wrong in {what}.";
    }

    private ref struct Input
    {
        private readonly ReadOnlySpan<byte> _data;
        private int _position;

        public Input(ReadOnlySpan<byte> data)
        {
            _data = data;
        }

        public string? Error { get; private set; }

        public ReadOnlySpan<byte> Read(int length)
        {
            if (Error != null || length > _data.Length - _position)
            {
                Fail("its length");
                return Zeros.AsSpan(0, length);
            }

            var result = _data.Slice(_position, length);
            _position += length;
            return result;
        }

        public uint ReadVarInt()
        {
            var value = 0u;
            for (var i = 0; i < 5; i++)
            {
                var next = Read(1)[0];
                value |= (uint)(next & 0x7f) << (7 * i);
                if ((next & 0x80) == 0)
                {
                    return value;
                }
            }

            Fail("an integer that's too long");
            return 0;
        }

        public void Fail(string what)
        {
            Error ??= what;
        }

        public string? End()
        {
            if (_position != _data.Length)
            {
                Fail("its length");
            }

            return Error;
        }
    }

    private ref struct TriangleState
    {
        public uint Next;
        public uint Last;
        private EdgeFifo _edges;
        private VertexFifo _vertices;
        private int _edgeCount;
        private int _vertexCount;

        public readonly (uint A, uint B) GetEdge(int age, ref Input input)
        {
            if (age >= Math.Min(_edgeCount, FifoSize))
            {
                input.Fail("an edge it hasn't had yet");
                return (0, 0);
            }

            var slot = (_edgeCount - 1 - age) & (FifoSize - 1);
            return (_edges[slot * 2], _edges[(slot * 2) + 1]);
        }

        public readonly uint GetVertex(int age, ref Input input)
        {
            if (age >= Math.Min(_vertexCount, FifoSize))
            {
                input.Fail("a vertex it hasn't had yet");
                return 0;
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
