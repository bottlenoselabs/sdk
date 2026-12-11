// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard;

internal static class FixedPoint
{
    public const long One = 0x10000;

    public static long Multiply(long a, long b)
    {
        var product = (long)(int)a * (int)b;
        var roundedUp = product + 0x8000 - (product < 0 ? 1 : 0);
        return (int)(roundedUp >> 16);
    }

    public static long Divide(long a, long b)
    {
        var isNegative = (a < 0) != (b < 0);
        var magnitudeA = (ulong)Math.Abs(a);
        var magnitudeB = (ulong)Math.Abs(b);
        var quotient = magnitudeB > 0 ? ((magnitudeA << 16) + (magnitudeB >> 1)) / magnitudeB : 0x7FFFFFFFUL;
        return isNegative ? -(long)quotient : (long)quotient;
    }

    public static long Length(long x, long y)
    {
        return (long)Math.Round(Math.Sqrt(((double)x * x) + ((double)y * y)));
    }
}
