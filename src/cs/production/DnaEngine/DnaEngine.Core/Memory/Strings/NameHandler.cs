// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.Memory.Strings;

[PublicAPI]
[InterpolatedStringHandler]
public ref struct NameHandler
{
    private NameBytes _bytes;
    private int _length;

    public NameHandler(int literalLength, int formattedCount)
    {
        IsWhole = true;
    }

    public bool IsWhole { get; private set; }

    public void AppendLiteral(string value)
    {
        Advance(MemoryUtf8.Write(value.AsSpan(), GetFree(), out var isWhole), isWhole);
    }

    public void AppendFormatted(ReadOnlySpan<char> value)
    {
        Advance(MemoryUtf8.Write(value, GetFree(), out var isWhole), isWhole);
    }

    public void AppendFormatted(string? value)
    {
        Advance(MemoryUtf8.Write(value.AsSpan(), GetFree(), out var isWhole), isWhole);
    }

    public void AppendFormatted<T>(T value)
        where T : IUtf8SpanFormattable
    {
        Advance(MemoryUtf8.Write(value, default, GetFree(), out var isWhole), isWhole);
    }

    public void AppendFormatted<T>(T value, string? format)
        where T : IUtf8SpanFormattable
    {
        Advance(MemoryUtf8.Write(value, format.AsSpan(), GetFree(), out var isWhole), isWhole);
    }

    [UnscopedRef]
    public readonly ReadOnlySpan<byte> AsUtf8()
    {
        return ((ReadOnlySpan<byte>)_bytes)[.._length];
    }

    [UnscopedRef]
    private Span<byte> GetFree()
    {
        return ((Span<byte>)_bytes)[_length..];
    }

    private void Advance(int length, bool isWhole)
    {
        _length += length;
        IsWhole &= isWhole;
    }
}
