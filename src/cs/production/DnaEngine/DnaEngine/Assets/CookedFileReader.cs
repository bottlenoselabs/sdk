// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers.Binary;
using System.Text;

namespace bottlenoselabs.DnaEngine;

internal struct CookedFileReader
{
    private const int MaximumStringLengthBytes = 5;

    private readonly ReadOnlyMemory<byte> _data;
    private int _position;

    public CookedFileReader(ReadOnlyMemory<byte> data, int position)
    {
        _data = data;
        _position = position;
    }

    public readonly int Remaining => _data.Length - _position;

    public bool TryReadInt32(out int value)
    {
        value = 0;
        if (Remaining < sizeof(int))
        {
            return false;
        }

        value = BinaryPrimitives.ReadInt32LittleEndian(_data.Span[_position..]);
        _position += sizeof(int);
        return true;
    }

    public bool TryReadUInt32(out uint value)
    {
        value = 0;
        if (Remaining < sizeof(uint))
        {
            return false;
        }

        value = BinaryPrimitives.ReadUInt32LittleEndian(_data.Span[_position..]);
        _position += sizeof(uint);
        return true;
    }

    public bool TryReadByte(out byte value)
    {
        value = 0;
        if (Remaining < sizeof(byte))
        {
            return false;
        }

        value = _data.Span[_position];
        _position += sizeof(byte);
        return true;
    }

    public bool TryReadInt64(out long value)
    {
        value = 0;
        if (Remaining < sizeof(long))
        {
            return false;
        }

        value = BinaryPrimitives.ReadInt64LittleEndian(_data.Span[_position..]);
        _position += sizeof(long);
        return true;
    }

    public bool TryReadSingle(out float value)
    {
        value = 0;
        if (Remaining < sizeof(float))
        {
            return false;
        }

        value = BinaryPrimitives.ReadSingleLittleEndian(_data.Span[_position..]);
        _position += sizeof(float);
        return true;
    }

    public bool TryReadCount(int maximum, out int count)
    {
        return TryReadInt32(out count) && count >= 0 && count <= maximum;
    }

    public bool TryReadBytes(out ReadOnlyMemory<byte> bytes)
    {
        bytes = default;
        if (!TryReadInt32(out var length) || length < 0 || length > Remaining)
        {
            return false;
        }

        bytes = _data.Slice(_position, length);
        _position += length;
        return true;
    }

    public bool TryReadString(out string value)
    {
        value = string.Empty;
        var span = _data.Span;
        var length = 0;
        for (var i = 0; ; i++)
        {
            if (i == MaximumStringLengthBytes || _position >= span.Length)
            {
                return false;
            }

            var part = span[_position++];
            length |= (part & 0x7F) << (7 * i);
            if ((part & 0x80) == 0)
            {
                break;
            }
        }

        if (length < 0 || length > Remaining)
        {
            return false;
        }

        value = Encoding.UTF8.GetString(span.Slice(_position, length));
        _position += length;
        return true;
    }
}
