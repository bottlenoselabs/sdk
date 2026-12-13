// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;
using System.Buffers.Text;
using System.Globalization;
using System.Text.Unicode;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Strings;

internal static class MemoryUtf8
{
    private const int MaximumFormatLength = 32;

    public static int Write(
        ReadOnlySpan<byte> utf8,
        Span<byte> destination,
        out bool isWhole)
    {
        var length = Math.Min(utf8.Length, destination.Length);
        while (length > 0 && length < utf8.Length && (utf8[length] & 0xC0) == 0x80)
        {
            length--;
        }

        utf8[..length].CopyTo(destination);
        isWhole = length == utf8.Length;
        return length;
    }

    public static int Write(
        ReadOnlySpan<char> text,
        Span<byte> destination,
        out bool isWhole)
    {
        var status = Utf8.FromUtf16(text, destination, out _, out var length);
        isWhole = status == OperationStatus.Done;
        return length;
    }

    public static int Write<T>(
        T value,
        ReadOnlySpan<char> format,
        Span<byte> destination,
        out bool isWhole)
        where T : IUtf8SpanFormattable, allows ref struct
    {
        isWhole = value.TryFormat(destination, out var length, format, CultureInfo.InvariantCulture);
        return isWhole ? length : 0;
    }

    public static int Format<T0, T1, T2, T3>(
        Span<byte> destination,
        ReadOnlySpan<byte> template,
        int valueCount,
        T0 value0,
        T1 value1,
        T2 value2,
        T3 value3,
        out bool isWhole)
        where T0 : IUtf8SpanFormattable, allows ref struct
        where T1 : IUtf8SpanFormattable, allows ref struct
        where T2 : IUtf8SpanFormattable, allows ref struct
        where T3 : IUtf8SpanFormattable, allows ref struct
    {
        return Format(destination, template, valueCount, value0, value1, value2, value3, default(MemoryUtf8NoValue), default(MemoryUtf8NoValue), out isWhole);
    }

    public static int Format<T0, T1, T2, T3, T4, T5>(
        Span<byte> destination,
        ReadOnlySpan<byte> template,
        int valueCount,
        T0 value0,
        T1 value1,
        T2 value2,
        T3 value3,
        T4 value4,
        T5 value5,
        out bool isWhole)
        where T0 : IUtf8SpanFormattable, allows ref struct
        where T1 : IUtf8SpanFormattable, allows ref struct
        where T2 : IUtf8SpanFormattable, allows ref struct
        where T3 : IUtf8SpanFormattable, allows ref struct
        where T4 : IUtf8SpanFormattable, allows ref struct
        where T5 : IUtf8SpanFormattable, allows ref struct
    {
        Span<char> format = stackalloc char[MaximumFormatLength];
        var written = 0;
        var index = 0;
        isWhole = true;
        while (index < template.Length && isWhole)
        {
            var rest = template[index..];
            var isEscaped = rest.Length > 1 && rest[0] == rest[1] && rest[0] is (byte)'{' or (byte)'}';
            if (isEscaped)
            {
                written += Write(rest[..1], destination[written..], out isWhole);
                index += 2;
                continue;
            }

            if (rest[0] != '{')
            {
                var literalLength = rest[1..].IndexOfAny((byte)'{', (byte)'}') + 1;
                var literal = literalLength == 0 ? rest : rest[..literalLength];
                written += Write(literal, destination[written..], out isWhole);
                index += literal.Length;
                continue;
            }

            var end = rest.IndexOf((byte)'}');
            if (end < 0)
            {
                Checks.Fail("A template has a '{{' without a '}}': {0}"u8, new MemoryUtf8Text(template));
                break;
            }

            index += end + 1;
            var placeholder = rest[1..end];
            if (!TryReadPlaceholder(placeholder, valueCount, format, out var valueIndex, out var formatLength))
            {
                Checks.Fail("A template has '{{{0}}}', but it was given {1} values: {2}"u8, new MemoryUtf8Text(placeholder), valueCount, new MemoryUtf8Text(template));
                continue;
            }

            var valueFormat = format[..formatLength];
            var free = destination[written..];
            written += valueIndex switch
            {
                0 => Write(value0, valueFormat, free, out isWhole),
                1 => Write(value1, valueFormat, free, out isWhole),
                2 => Write(value2, valueFormat, free, out isWhole),
                3 => Write(value3, valueFormat, free, out isWhole),
                4 => Write(value4, valueFormat, free, out isWhole),
                _ => Write(value5, valueFormat, free, out isWhole),
            };
        }

        return written;
    }

    public static int GetHashCode(ReadOnlySpan<byte> utf8)
    {
        var hash = default(HashCode);
        hash.AddBytes(utf8);
        return hash.ToHashCode();
    }

    private static bool TryReadPlaceholder(
        ReadOnlySpan<byte> placeholder,
        int valueCount,
        Span<char> format,
        out int valueIndex,
        out int formatLength)
    {
        var colon = placeholder.IndexOf((byte)':');
        var digits = colon < 0 ? placeholder : placeholder[..colon];
        var formatBytes = colon < 0 ? default : placeholder[(colon + 1)..];
        formatLength = formatBytes.Length;
        var isIndex = Utf8Parser.TryParse(digits, out valueIndex, out var consumed) && consumed == digits.Length;
        if (!isIndex || valueIndex < 0 || valueIndex >= valueCount || formatLength > format.Length)
        {
            return false;
        }

        for (var i = 0; i < formatLength; i++)
        {
            format[i] = (char)formatBytes[i];
        }

        return true;
    }

    public static bool TryFormat(
        ReadOnlySpan<byte> utf8,
        Span<char> destination,
        out int charsWritten)
    {
        return Utf8.ToUtf16(utf8, destination, out _, out charsWritten) == OperationStatus.Done;
    }

    public static bool TryFormat(
        ReadOnlySpan<byte> utf8,
        Span<byte> destination,
        out int bytesWritten)
    {
        bytesWritten = utf8.TryCopyTo(destination) ? utf8.Length : 0;
        return bytesWritten == utf8.Length;
    }
}
