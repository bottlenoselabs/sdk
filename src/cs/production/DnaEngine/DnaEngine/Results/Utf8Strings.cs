// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Text;

namespace bottlenoselabs.DnaEngine;

internal static class Utf8Strings
{
    private const int MaximumLength = 4096;

    public static string ToString<T>(in T value)
        where T : IUtf8SpanFormattable
    {
        Span<byte> text = stackalloc byte[MaximumLength];
        _ = value.TryFormat(text, out var length, default, CultureInfo.InvariantCulture);
        return Encoding.UTF8.GetString(text[..length]);
    }
}
