// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Strings;

[PublicAPI]
public readonly ref struct MemoryUtf8Text(ReadOnlySpan<byte> utf8) : IUtf8SpanFormattable
{
    private readonly ReadOnlySpan<byte> _utf8 = utf8;

    public bool TryFormat(
        Span<byte> utf8Destination,
        out int bytesWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        return MemoryUtf8.TryFormat(_utf8, utf8Destination, out bytesWritten);
    }
}
