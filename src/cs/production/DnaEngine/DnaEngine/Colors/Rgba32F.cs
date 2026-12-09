// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[StructLayout(LayoutKind.Sequential)]
public partial struct Rgba32F : IEquatable<Rgba32F>
{
    public float R;

    public float G;

    public float B;

    public float A;

    public Rgba32F(
        float r,
        float g,
        float b,
        float a)
    {
        R = r;
        G = g;
        B = b;
        A = a;
    }

    public Rgba32F(uint value)
    {
        R = ((value >> 24) & 0xFF) / 255f;
        G = ((value >> 16) & 0xFF) / 255f;
        B = ((value >> 8) & 0xFF) / 255f;
        A = (value & 0xFF) / 255f;
    }

    public Rgba32F(string value)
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

        R = ((u >> 24) & 0xFF) / 255f;
        G = ((u >> 16) & 0xFF) / 255f;
        B = ((u >> 8) & 0xFF) / 255f;
        A = (u & 0xFF) / 255f;
    }

    public Rgba32F(Vector4 vector4)
    {
        R = vector4.X;
        G = vector4.Y;
        B = vector4.Z;
        A = vector4.W;
    }

    public static bool operator ==(Rgba32F a, Rgba32F b)
    {
        return a.Equals(b);
    }

    public static bool operator !=(Rgba32F a, Rgba32F b)
    {
        return !(a == b);
    }

    public static Rgba32F operator -(Rgba32F b, Rgba32F a)
    {
        var red = Math.Max(b.R - a.R, 0);
        var green = Math.Max(b.G - a.G, 0);
        var blue = Math.Max(b.B - a.B, 0);
        var alpha = Math.Max(b.A - a.A, 0);
        return new Rgba32F(red, green, blue, alpha);
    }

    public static Rgba32F Subtract(Rgba32F b, Rgba32F a)
    {
        var red = Math.Max(b.R - a.R, 0);
        var green = Math.Max(b.G - a.G, 0);
        var blue = Math.Max(b.B - a.B, 0);
        var alpha = Math.Max(b.A - a.A, 0);
        return new Rgba32F(red, green, blue, alpha);
    }

    public static Rgba32F operator +(Rgba32F a, Rgba32F b)
    {
        var red = a.R + b.R;
        var green = a.G + b.G;
        var blue = a.B + b.B;
        var alpha = a.A + b.A;
        return new Rgba32F(red, green, blue, alpha);
    }

    public static Rgba32F Add(Rgba32F a, Rgba32F b)
    {
        var red = a.R + b.R;
        var green = a.G + b.G;
        var blue = a.B + b.B;
        var alpha = a.A + b.A;
        return new Rgba32F(red, green, blue, alpha);
    }

    public static implicit operator Rgba32F(uint value)
    {
        return new Rgba32F(value);
    }

    public static Rgba32F ToRgba32F(uint value)
    {
        return new Rgba32F(value);
    }

    public static implicit operator Rgba32F(string value)
    {
        return new Rgba32F(value);
    }

    public static implicit operator Rgba32F(Vector4 value)
    {
        return new Rgba32F(value);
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

    public readonly bool Equals(Rgba32F other)
    {
        return R.Equals(other.R) && G.Equals(other.G) && B.Equals(other.B) && A.Equals(other.A);
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is Rgba32F other && Equals(other);
    }

    internal readonly SDL_FColor ToSdl()
    {
        return Unsafe.BitCast<Rgba32F, SDL_FColor>(this);
    }
}
