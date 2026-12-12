// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Memory.Strings;

[PublicAPI]
[InterpolatedStringHandler]
public ref struct MemoryStringDynamicSizeHandler
{
    private readonly MemoryStringDynamicSize _text;

    public MemoryStringDynamicSizeHandler(
        int literalLength,
        int formattedCount,
        MemoryStringDynamicSize text)
    {
        _text = text;
        IsWhole = true;
    }

    public bool IsWhole { get; private set; }

    public void AppendLiteral(string value)
    {
        IsWhole &= _text.Append(value.AsSpan());
    }

    public void AppendFormatted(ReadOnlySpan<char> value)
    {
        IsWhole &= _text.Append(value);
    }

    public void AppendFormatted(string? value)
    {
        IsWhole &= _text.Append(value.AsSpan());
    }

    public void AppendFormatted<T>(T value)
        where T : IUtf8SpanFormattable
    {
        IsWhole &= _text.Append(value);
    }

    public void AppendFormatted<T>(T value, string? format)
        where T : IUtf8SpanFormattable
    {
        IsWhole &= _text.Append(value, format.AsSpan());
    }
}
