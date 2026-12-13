// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Diagnostics;

[PublicAPI]
public static class Checks
{
    public const string IsEnabledSwitch = "bottlenoselabs.Sdk.Game.Dna.Framework.IsEnabledChecks";

    private static readonly bool IsEnabledValue = !AppContext.TryGetSwitch(IsEnabledSwitch, out var isEnabled) || isEnabled;

    [FeatureSwitchDefinition(IsEnabledSwitch)]
    public static bool IsEnabled => IsEnabledValue;

    public static void Fail(ReadOnlySpan<byte> message)
    {
        Log.Write(LogLevel.Error, LogEventId.CheckFailed, message);
        Break();
    }

    public static void Fail<T0>(
        ReadOnlySpan<byte> template,
        T0 value0)
        where T0 : IUtf8SpanFormattable, allows ref struct
    {
        Log.Write(LogLevel.Error, LogEventId.CheckFailed, template, value0);
        Break();
    }

    public static void Fail<T0, T1>(
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1)
        where T0 : IUtf8SpanFormattable, allows ref struct
        where T1 : IUtf8SpanFormattable, allows ref struct
    {
        Log.Write(LogLevel.Error, LogEventId.CheckFailed, template, value0, value1);
        Break();
    }

    public static void Fail<T0, T1, T2>(
        ReadOnlySpan<byte> template,
        T0 value0,
        T1 value1,
        T2 value2)
        where T0 : IUtf8SpanFormattable, allows ref struct
        where T1 : IUtf8SpanFormattable, allows ref struct
        where T2 : IUtf8SpanFormattable, allows ref struct
    {
        Log.Write(LogLevel.Error, LogEventId.CheckFailed, template, value0, value1, value2);
        Break();
    }

    public static void Fail<T0, T1, T2, T3>(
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
        Log.Write(LogLevel.Error, LogEventId.CheckFailed, template, value0, value1, value2, value3);
        Break();
    }

    public static void Fail<T0, T1, T2, T3, T4>(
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
        Log.Write(LogLevel.Error, LogEventId.CheckFailed, template, value0, value1, value2, value3, value4);
        Break();
    }

    public static void Fail<T0, T1, T2, T3, T4, T5>(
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
        Log.Write(LogLevel.Error, LogEventId.CheckFailed, template, value0, value1, value2, value3, value4, value5);
        Break();
    }

    private static void Break()
    {
        if (Debugger.IsAttached)
        {
            Debugger.Break();
        }
    }
}
