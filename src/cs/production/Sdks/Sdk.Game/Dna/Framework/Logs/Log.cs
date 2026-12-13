// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Logs;

internal static unsafe class Log
{
    private const int MaximumLength = 4096;

    private static MemoryUtf8NoValue NoValue => default;

    public static delegate*<LogLevel, int, ReadOnlySpan<byte>, void> Writer { get; set; }

    public static void Write(
        LogLevel level,
        int eventId,
        ReadOnlySpan<byte> message)
    {
        var writer = Writer;
        if (writer != null)
        {
            writer(level, eventId, message);
        }
    }

    public static void Write<T0>(
        LogLevel level,
        int eventId,
        ReadOnlySpan<byte> template,
        T0 value0)
        where T0 : IUtf8SpanFormattable, allows ref struct
    {
        Write(level, eventId, template, 1, value0, NoValue, NoValue, NoValue, NoValue, NoValue);
    }

    public static void Write<T0, T1>(
        LogLevel level,
        int eventId,
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1)
        where T0 : IUtf8SpanFormattable, allows ref struct
        where T1 : IUtf8SpanFormattable, allows ref struct
    {
        Write(level, eventId, template, 2, value0, value1, NoValue, NoValue, NoValue, NoValue);
    }

    public static void Write<T0, T1, T2>(
        LogLevel level,
        int eventId,
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1,
        T2 value2)
        where T0 : IUtf8SpanFormattable, allows ref struct
        where T1 : IUtf8SpanFormattable, allows ref struct
        where T2 : IUtf8SpanFormattable, allows ref struct
    {
        Write(level, eventId, template, 3, value0, value1, value2, NoValue, NoValue, NoValue);
    }

    public static void Write<T0, T1, T2, T3>(
        LogLevel level,
        int eventId,
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1,
        T2 value2,
        T3 value3)
        where T0 : IUtf8SpanFormattable, allows ref struct
        where T1 : IUtf8SpanFormattable, allows ref struct
        where T2 : IUtf8SpanFormattable, allows ref struct
        where T3 : IUtf8SpanFormattable, allows ref struct
    {
        Write(level, eventId, template, 4, value0, value1, value2, value3, NoValue, NoValue);
    }

    public static void Write<T0, T1, T2, T3, T4>(
        LogLevel level,
        int eventId,
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1,
        T2 value2,
        T3 value3,
        T4 value4)
        where T0 : IUtf8SpanFormattable, allows ref struct
        where T1 : IUtf8SpanFormattable, allows ref struct
        where T2 : IUtf8SpanFormattable, allows ref struct
        where T3 : IUtf8SpanFormattable, allows ref struct
        where T4 : IUtf8SpanFormattable, allows ref struct
    {
        Write(level, eventId, template, 5, value0, value1, value2, value3, value4, NoValue);
    }

    public static void Write<T0, T1, T2, T3, T4, T5>(
        LogLevel level,
        int eventId,
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1,
        T2 value2,
        T3 value3,
        T4 value4,
        T5 value5)
        where T0 : IUtf8SpanFormattable, allows ref struct
        where T1 : IUtf8SpanFormattable, allows ref struct
        where T2 : IUtf8SpanFormattable, allows ref struct
        where T3 : IUtf8SpanFormattable, allows ref struct
        where T4 : IUtf8SpanFormattable, allows ref struct
        where T5 : IUtf8SpanFormattable, allows ref struct
    {
        Write(level, eventId, template, 6, value0, value1, value2, value3, value4, value5);
    }

    private static void Write<T0, T1, T2, T3, T4, T5>(
        LogLevel level,
        int eventId,
        ReadOnlySpan<byte> template,
        int valueCount,
        T0 value0,
        T1 value1,
        T2 value2,
        T3 value3,
        T4 value4,
        T5 value5)
        where T0 : IUtf8SpanFormattable, allows ref struct
        where T1 : IUtf8SpanFormattable, allows ref struct
        where T2 : IUtf8SpanFormattable, allows ref struct
        where T3 : IUtf8SpanFormattable, allows ref struct
        where T4 : IUtf8SpanFormattable, allows ref struct
        where T5 : IUtf8SpanFormattable, allows ref struct
    {
        if (Writer == null)
        {
            return;
        }

        Span<byte> message = stackalloc byte[MaximumLength];
        var length = MemoryUtf8.Format(message, template, valueCount, value0, value1, value2, value3, value4, value5, out _);
        Write(level, eventId, message[..length]);
    }
}
