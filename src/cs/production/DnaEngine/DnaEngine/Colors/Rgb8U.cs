// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public partial struct Rgb8U : IEquatable<Rgb8U>
{
    public byte R;

    public byte G;

    public byte B;

    public Rgb8U(
        byte r,
        byte g,
        byte b)
    {
        R = r;
        G = g;
        B = b;
    }

    public Rgb8U(uint value)
    {
        R = (byte)((value >> 16) & 0xFF);
        G = (byte)((value >> 8) & 0xFF);
        B = (byte)(value & 0xFF);
    }

    public Rgb8U(string value)
    {
        var span = value.AsSpan();
        if (span[0] == '#')
        {
            span = span[1..];
        }

        if (!uint.TryParse(span, NumberStyles.HexNumber, null, out var u))
        {
            throw new ArgumentException($"Failed to parse the hex rgba '{value}' as an unsigned 32-bit integer.");
        }

        u = uint.Parse(span, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        R = (byte)((u >> 16) & 0xFF);
        G = (byte)((u >> 8) & 0xFF);
        B = (byte)(u & 0xFF);
    }

    public static bool operator ==(Rgb8U a, Rgb8U b)
    {
        return a.Equals(b);
    }

    public static bool operator !=(Rgb8U a, Rgb8U b)
    {
        return !(a == b);
    }

    public static Rgb8U operator -(Rgb8U b, Rgb8U a)
    {
        var red = (byte)Math.Max(b.R - a.R, 0);
        var green = (byte)Math.Max(b.G - a.G, 0);
        var blue = (byte)Math.Max(b.B - a.B, 0);
        return new Rgb8U(red, green, blue);
    }

    public static Rgb8U Subtract(Rgb8U b, Rgb8U a)
    {
        var red = (byte)Math.Max(b.R - a.R, 0);
        var green = (byte)Math.Max(b.G - a.G, 0);
        var blue = (byte)Math.Max(b.B - a.B, 0);
        return new Rgb8U(red, green, blue);
    }

    public static Rgb8U operator +(Rgb8U a, Rgb8U b)
    {
        var red = (byte)(a.R + b.R);
        var green = (byte)(a.G + b.G);
        var blue = (byte)(a.B + b.B);
        return new Rgb8U(red, green, blue);
    }

    public static Rgb8U Add(Rgb8U a, Rgb8U b)
    {
        var red = (byte)(a.R + b.R);
        var green = (byte)(a.G + b.G);
        var blue = (byte)(a.B + b.B);
        return new Rgb8U(red, green, blue);
    }

    public static implicit operator Rgb8U(uint value)
    {
        return new Rgb8U(value);
    }

    public static Rgb8U ToRgb8U(uint value)
    {
        return new Rgb8U(value);
    }

    public static implicit operator Rgb8U(string value)
    {
        return new Rgb8U(value);
    }

    public override readonly string ToString()
    {
        return $"R:{R}, G:{G}, B:{B}";
    }

    [SuppressMessage("ReSharper", "NonReadonlyMemberInGetHashCode", Justification = "Mutable value type.")]
    public override readonly int GetHashCode()
    {
        return HashCode.Combine(R, G, B);
    }

    public readonly bool Equals(Rgb8U other)
    {
        return R == other.R && G == other.G && B == other.B;
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is Rgb8U other && Equals(other);
    }
}
