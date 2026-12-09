// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public partial struct Rgba8U : IEquatable<Rgba8U>
{
    public byte R;

    public byte G;

    public byte B;

    public byte A;

    public Rgba8U(
        byte r,
        byte g,
        byte b,
        byte a)
    {
        R = r;
        G = g;
        B = b;
        A = a;
    }

    public Rgba8U(uint value)
    {
        R = (byte)((value >> 24) & 0xFF);
        G = (byte)((value >> 16) & 0xFF);
        B = (byte)((value >> 8) & 0xFF);
        A = (byte)(value & 0xFF);
    }

    public Rgba8U(string value)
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

        R = (byte)((u >> 24) & 0xFF);
        G = (byte)((u >> 16) & 0xFF);
        B = (byte)((u >> 8) & 0xFF);
        A = (byte)(u & 0xFF);
    }

    public static bool operator ==(Rgba8U a, Rgba8U b)
    {
        return a.Equals(b);
    }

    public static bool operator !=(Rgba8U a, Rgba8U b)
    {
        return !(a == b);
    }

    public static Rgba8U operator -(Rgba8U b, Rgba8U a)
    {
        var red = (byte)Math.Max(b.R - a.R, 0);
        var green = (byte)Math.Max(b.G - a.G, 0);
        var blue = (byte)Math.Max(b.B - a.B, 0);
        var alpha = (byte)Math.Max(b.A - a.A, 0);
        return new Rgba8U(red, green, blue, alpha);
    }

    public static Rgba8U Subtract(Rgba8U b, Rgba8U a)
    {
        var red = (byte)Math.Max(b.R - a.R, 0);
        var green = (byte)Math.Max(b.G - a.G, 0);
        var blue = (byte)Math.Max(b.B - a.B, 0);
        var alpha = (byte)Math.Max(b.A - a.A, 0);
        return new Rgba8U(red, green, blue, alpha);
    }

    public static Rgba8U operator +(Rgba8U a, Rgba8U b)
    {
        var red = (byte)(a.R + b.R);
        var green = (byte)(a.G + b.G);
        var blue = (byte)(a.B + b.B);
        var alpha = (byte)(a.A + b.A);
        return new Rgba8U(red, green, blue, alpha);
    }

    public static Rgba8U Add(Rgba8U a, Rgba8U b)
    {
        var red = (byte)(a.R + b.R);
        var green = (byte)(a.G + b.G);
        var blue = (byte)(a.B + b.B);
        var alpha = (byte)(a.A + b.A);
        return new Rgba8U(red, green, blue, alpha);
    }

    public static implicit operator Rgba8U(uint value)
    {
        return new Rgba8U(value);
    }

    public static Rgba8U ToRgba8U(uint value)
    {
        return new Rgba8U(value);
    }

    public static implicit operator Rgba8U(string value)
    {
        return new Rgba8U(value);
    }

    public override readonly string ToString()
    {
        return $"R:{R}, G:{G}, B:{B}, A:{A}";
    }

    [SuppressMessage("ReSharper", "NonReadonlyMemberInGetHashCode", Justification = "Mutable value type.")]
    public override readonly int GetHashCode()
    {
        return HashCode.Combine(R, G, B, A);
    }

    public readonly bool Equals(Rgba8U other)
    {
        return R == other.R && G == other.G && B == other.B && A == other.A;
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is Rgba8U other && Equals(other);
    }

    internal readonly SDL_Color ToSdl()
    {
        return Unsafe.BitCast<Rgba8U, SDL_Color>(this);
    }
}
