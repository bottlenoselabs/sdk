// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Unicode;

namespace bottlenoselabs.DnaEngine.Memory.Strings;

internal static class MemoryUtf8
{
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
        where T : IUtf8SpanFormattable
    {
        isWhole = value.TryFormat(destination, out var length, format, CultureInfo.InvariantCulture);
        return isWhole ? length : 0;
    }

    public static int GetHashCode(ReadOnlySpan<byte> utf8)
    {
        var hash = default(HashCode);
        hash.AddBytes(utf8);
        return hash.ToHashCode();
    }

    public static string ToString(ReadOnlySpan<byte> utf8)
    {
        return Encoding.UTF8.GetString(utf8);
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
