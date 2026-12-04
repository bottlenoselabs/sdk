// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.Intrinsics;

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     A shader in C#, in a file named <c>&lt;name&gt;.shader.cs</c>, which Assetyard cooks to <c>&lt;name&gt;.shader</c>. Its functions
///     <c>VertexMain</c> and <c>FragmentMain</c> are its stages, and the parameters of its constructor are what the game pushes.
/// </summary>
/// <remarks>
///     The functions here are those of HLSL. Those of <see cref="MathF" /> and the vectors of <see cref="System.Numerics" /> can be used
///     too. On the CPU, such as in a test, they use SIMD where .NET does.
/// </remarks>
public abstract class Shader
{
    /// <summary>The value without its sign.</summary>
    [Hlsl("abs")]
    public static float Abs(float value)
    {
        return MathF.Abs(value);
    }

    /// <summary>The value without its sign. Each of the values on its own.</summary>
    [Hlsl("abs")]
    public static Vector2 Abs(Vector2 value)
    {
        return Vector2.Abs(value);
    }

    /// <summary>The value without its sign. Each of the values on its own.</summary>
    [Hlsl("abs")]
    public static Vector3 Abs(Vector3 value)
    {
        return Vector3.Abs(value);
    }

    /// <summary>The value without its sign. Each of the values on its own.</summary>
    [Hlsl("abs")]
    public static Vector4 Abs(Vector4 value)
    {
        return Vector4.Abs(value);
    }

    /// <summary>The sine of an angle in radians.</summary>
    [Hlsl("sin")]
    public static float Sin(float angle)
    {
        return MathF.Sin(angle);
    }

    /// <summary>The sine of an angle in radians. Each of the values on its own.</summary>
    [Hlsl("sin")]
    public static Vector2 Sin(Vector2 angle)
    {
        return Vector2.Sin(angle);
    }

    /// <summary>The sine of an angle in radians. Each of the values on its own.</summary>
    [Hlsl("sin")]
    public static Vector3 Sin(Vector3 angle)
    {
        return Vector3.Sin(angle);
    }

    /// <summary>The sine of an angle in radians. Each of the values on its own.</summary>
    [Hlsl("sin")]
    public static Vector4 Sin(Vector4 angle)
    {
        return Vector4.Sin(angle);
    }

    /// <summary>The cosine of an angle in radians.</summary>
    [Hlsl("cos")]
    public static float Cos(float angle)
    {
        return MathF.Cos(angle);
    }

    /// <summary>The cosine of an angle in radians. Each of the values on its own.</summary>
    [Hlsl("cos")]
    public static Vector2 Cos(Vector2 angle)
    {
        return Vector2.Cos(angle);
    }

    /// <summary>The cosine of an angle in radians. Each of the values on its own.</summary>
    [Hlsl("cos")]
    public static Vector3 Cos(Vector3 angle)
    {
        return Vector3.Cos(angle);
    }

    /// <summary>The cosine of an angle in radians. Each of the values on its own.</summary>
    [Hlsl("cos")]
    public static Vector4 Cos(Vector4 angle)
    {
        return Vector4.Cos(angle);
    }

    /// <summary>The number e to the power of the value.</summary>
    [Hlsl("exp")]
    public static float Exp(float value)
    {
        return MathF.Exp(value);
    }

    /// <summary>The number e to the power of the value. Each of the values on its own.</summary>
    [Hlsl("exp")]
    public static Vector2 Exp(Vector2 value)
    {
        return Vector2.Exp(value);
    }

    /// <summary>The number e to the power of the value. Each of the values on its own.</summary>
    [Hlsl("exp")]
    public static Vector3 Exp(Vector3 value)
    {
        return Vector3.Exp(value);
    }

    /// <summary>The number e to the power of the value. Each of the values on its own.</summary>
    [Hlsl("exp")]
    public static Vector4 Exp(Vector4 value)
    {
        return Vector4.Exp(value);
    }

    /// <summary>The square root.</summary>
    [Hlsl("sqrt")]
    public static float Sqrt(float value)
    {
        return MathF.Sqrt(value);
    }

    /// <summary>The square root. Each of the values on its own.</summary>
    [Hlsl("sqrt")]
    public static Vector2 Sqrt(Vector2 value)
    {
        return Vector2.SquareRoot(value);
    }

    /// <summary>The square root. Each of the values on its own.</summary>
    [Hlsl("sqrt")]
    public static Vector3 Sqrt(Vector3 value)
    {
        return Vector3.SquareRoot(value);
    }

    /// <summary>The square root. Each of the values on its own.</summary>
    [Hlsl("sqrt")]
    public static Vector4 Sqrt(Vector4 value)
    {
        return Vector4.SquareRoot(value);
    }

    /// <summary>The next whole number below.</summary>
    [Hlsl("floor")]
    public static float Floor(float value)
    {
        return MathF.Floor(value);
    }

    /// <summary>The next whole number below. Each of the values on its own.</summary>
    [Hlsl("floor")]
    public static Vector2 Floor(Vector2 value)
    {
        return Vector128.Floor(value.AsVector128()).AsVector2();
    }

    /// <summary>The next whole number below. Each of the values on its own.</summary>
    [Hlsl("floor")]
    public static Vector3 Floor(Vector3 value)
    {
        return Vector128.Floor(value.AsVector128()).AsVector3();
    }

    /// <summary>The next whole number below. Each of the values on its own.</summary>
    [Hlsl("floor")]
    public static Vector4 Floor(Vector4 value)
    {
        return Vector128.Floor(value.AsVector128()).AsVector4();
    }

    /// <summary>What is left after <see cref="Floor(float)" />: from 0 to 1.</summary>
    [Hlsl("frac")]
    public static float Frac(float value)
    {
        return value - MathF.Floor(value);
    }

    /// <summary>What is left after <see cref="Floor(float)" />: from 0 to 1. Each of the values on its own.</summary>
    [Hlsl("frac")]
    public static Vector2 Frac(Vector2 value)
    {
        return value - Floor(value);
    }

    /// <summary>What is left after <see cref="Floor(float)" />: from 0 to 1. Each of the values on its own.</summary>
    [Hlsl("frac")]
    public static Vector3 Frac(Vector3 value)
    {
        return value - Floor(value);
    }

    /// <summary>What is left after <see cref="Floor(float)" />: from 0 to 1. Each of the values on its own.</summary>
    [Hlsl("frac")]
    public static Vector4 Frac(Vector4 value)
    {
        return value - Floor(value);
    }

    /// <summary>The value, but not below 0 or above 1.</summary>
    [Hlsl("saturate")]
    public static float Saturate(float value)
    {
        return Math.Clamp(value, 0, 1);
    }

    /// <summary>The value, but not below 0 or above 1. Each of the values on its own.</summary>
    [Hlsl("saturate")]
    public static Vector2 Saturate(Vector2 value)
    {
        return Vector2.Clamp(value, Vector2.Zero, Vector2.One);
    }

    /// <summary>The value, but not below 0 or above 1. Each of the values on its own.</summary>
    [Hlsl("saturate")]
    public static Vector3 Saturate(Vector3 value)
    {
        return Vector3.Clamp(value, Vector3.Zero, Vector3.One);
    }

    /// <summary>The value, but not below 0 or above 1. Each of the values on its own.</summary>
    [Hlsl("saturate")]
    public static Vector4 Saturate(Vector4 value)
    {
        return Vector4.Clamp(value, Vector4.Zero, Vector4.One);
    }

    /// <summary>The smaller one.</summary>
    [Hlsl("min")]
    public static float Min(float a, float b)
    {
        return MathF.Min(a, b);
    }

    /// <summary>The smaller one. Each of the values on its own.</summary>
    [Hlsl("min")]
    public static Vector2 Min(Vector2 a, Vector2 b)
    {
        return Vector2.Min(a, b);
    }

    /// <summary>The smaller one. Each of the values on its own.</summary>
    [Hlsl("min")]
    public static Vector3 Min(Vector3 a, Vector3 b)
    {
        return Vector3.Min(a, b);
    }

    /// <summary>The smaller one. Each of the values on its own.</summary>
    [Hlsl("min")]
    public static Vector4 Min(Vector4 a, Vector4 b)
    {
        return Vector4.Min(a, b);
    }

    /// <summary>The larger one.</summary>
    [Hlsl("max")]
    public static float Max(float a, float b)
    {
        return MathF.Max(a, b);
    }

    /// <summary>The larger one. Each of the values on its own.</summary>
    [Hlsl("max")]
    public static Vector2 Max(Vector2 a, Vector2 b)
    {
        return Vector2.Max(a, b);
    }

    /// <summary>The larger one. Each of the values on its own.</summary>
    [Hlsl("max")]
    public static Vector3 Max(Vector3 a, Vector3 b)
    {
        return Vector3.Max(a, b);
    }

    /// <summary>The larger one. Each of the values on its own.</summary>
    [Hlsl("max")]
    public static Vector4 Max(Vector4 a, Vector4 b)
    {
        return Vector4.Max(a, b);
    }

    /// <summary>The value to the power of the exponent.</summary>
    [Hlsl("pow")]
    public static float Pow(float value, float exponent)
    {
        return MathF.Pow(value, exponent);
    }

    /// <summary>The value to the power of the exponent. Each of the values on its own.</summary>
    [Hlsl("pow")]
    public static Vector2 Pow(Vector2 value, Vector2 exponent)
    {
        return new Vector2(MathF.Pow(value.X, exponent.X), MathF.Pow(value.Y, exponent.Y));
    }

    /// <summary>The value to the power of the exponent. Each of the values on its own.</summary>
    [Hlsl("pow")]
    public static Vector3 Pow(Vector3 value, Vector3 exponent)
    {
        return new Vector3(Pow(value.XY, exponent.XY), MathF.Pow(value.Z, exponent.Z));
    }

    /// <summary>The value to the power of the exponent. Each of the values on its own.</summary>
    [Hlsl("pow")]
    public static Vector4 Pow(Vector4 value, Vector4 exponent)
    {
        return new Vector4(Pow(value.XYZ, exponent.XYZ), MathF.Pow(value.W, exponent.W));
    }

    /// <summary>The value, but not below the minimum or above the maximum.</summary>
    [Hlsl("clamp")]
    public static float Clamp(
        float value,
        float minimum,
        float maximum)
    {
        return MathF.Min(MathF.Max(value, minimum), maximum);
    }

    /// <summary>The value, but not below the minimum or above the maximum. Each of the values on its own.</summary>
    [Hlsl("clamp")]
    public static Vector2 Clamp(
        Vector2 value,
        Vector2 minimum,
        Vector2 maximum)
    {
        return Vector2.Clamp(value, minimum, maximum);
    }

    /// <summary>The value, but not below the minimum or above the maximum. Each of the values on its own.</summary>
    [Hlsl("clamp")]
    public static Vector3 Clamp(
        Vector3 value,
        Vector3 minimum,
        Vector3 maximum)
    {
        return Vector3.Clamp(value, minimum, maximum);
    }

    /// <summary>The value, but not below the minimum or above the maximum. Each of the values on its own.</summary>
    [Hlsl("clamp")]
    public static Vector4 Clamp(
        Vector4 value,
        Vector4 minimum,
        Vector4 maximum)
    {
        return Vector4.Clamp(value, minimum, maximum);
    }

    /// <summary>From a, when the amount is 0, to b, when it is 1.</summary>
    [Hlsl("lerp")]
    public static float Lerp(
        float a,
        float b,
        float amount)
    {
        return a + ((b - a) * amount);
    }

    /// <summary>From a, when the amount is 0, to b, when it is 1.</summary>
    [Hlsl("lerp")]
    public static Vector2 Lerp(
        Vector2 a,
        Vector2 b,
        float amount)
    {
        return a + ((b - a) * amount);
    }

    /// <summary>From a, when the amount is 0, to b, when it is 1.</summary>
    [Hlsl("lerp")]
    public static Vector3 Lerp(
        Vector3 a,
        Vector3 b,
        float amount)
    {
        return a + ((b - a) * amount);
    }

    /// <summary>From a, when the amount is 0, to b, when it is 1.</summary>
    [Hlsl("lerp")]
    public static Vector4 Lerp(
        Vector4 a,
        Vector4 b,
        float amount)
    {
        return a + ((b - a) * amount);
    }

    /// <summary>1 from the edge on, and 0 below it.</summary>
    [Hlsl("step")]
    public static float Step(float edge, float value)
    {
        return value >= edge ? 1 : 0;
    }

    /// <summary>From 0 at the start to 1 at the end, slower near both.</summary>
    [Hlsl("smoothstep")]
    public static float SmoothStep(
        float start,
        float end,
        float value)
    {
        return SmoothStepCore(Saturate((value - start) / (end - start)));
    }

    /// <summary>The dot product.</summary>
    [Hlsl("dot")]
    public static float Dot(Vector2 a, Vector2 b)
    {
        return Vector2.Dot(a, b);
    }

    /// <summary>How long the vector is.</summary>
    [Hlsl("length")]
    public static float Length(Vector2 vector)
    {
        return vector.Length();
    }

    /// <summary>How far two points are from each other.</summary>
    [Hlsl("distance")]
    public static float Distance(Vector2 a, Vector2 b)
    {
        return Vector2.Distance(a, b);
    }

    /// <summary>The vector with a length of 1.</summary>
    [Hlsl("normalize")]
    public static Vector2 Normalize(Vector2 vector)
    {
        return Vector2.Normalize(vector);
    }

    /// <summary>The dot product.</summary>
    [Hlsl("dot")]
    public static float Dot(Vector3 a, Vector3 b)
    {
        return Vector3.Dot(a, b);
    }

    /// <summary>How long the vector is.</summary>
    [Hlsl("length")]
    public static float Length(Vector3 vector)
    {
        return vector.Length();
    }

    /// <summary>How far two points are from each other.</summary>
    [Hlsl("distance")]
    public static float Distance(Vector3 a, Vector3 b)
    {
        return Vector3.Distance(a, b);
    }

    /// <summary>The vector with a length of 1.</summary>
    [Hlsl("normalize")]
    public static Vector3 Normalize(Vector3 vector)
    {
        return Vector3.Normalize(vector);
    }

    /// <summary>The dot product.</summary>
    [Hlsl("dot")]
    public static float Dot(Vector4 a, Vector4 b)
    {
        return Vector4.Dot(a, b);
    }

    /// <summary>How long the vector is.</summary>
    [Hlsl("length")]
    public static float Length(Vector4 vector)
    {
        return vector.Length();
    }

    /// <summary>How far two points are from each other.</summary>
    [Hlsl("distance")]
    public static float Distance(Vector4 a, Vector4 b)
    {
        return Vector4.Distance(a, b);
    }

    /// <summary>The vector with a length of 1.</summary>
    [Hlsl("normalize")]
    public static Vector4 Normalize(Vector4 vector)
    {
        return Vector4.Normalize(vector);
    }

    /// <summary>The cross product.</summary>
    [Hlsl("cross")]
    public static Vector3 Cross(Vector3 a, Vector3 b)
    {
        return Vector3.Cross(a, b);
    }

    /// <summary>The direction after it is mirrored by a surface with the normal.</summary>
    [Hlsl("reflect")]
    public static Vector2 Reflect(Vector2 direction, Vector2 normal)
    {
        return Vector2.Reflect(direction, normal);
    }

    /// <summary>The direction after it is mirrored by a surface with the normal.</summary>
    [Hlsl("reflect")]
    public static Vector3 Reflect(Vector3 direction, Vector3 normal)
    {
        return Vector3.Reflect(direction, normal);
    }

    /// <summary>How much a value changes from this pixel to the pixel to the right. Only in the fragment stage, and not on the CPU.</summary>
    /// <exception cref="NotSupportedException">It runs on the CPU, where there are no other pixels.</exception>
    [Hlsl("ddx")]
    public static float Ddx(float value)
    {
        throw CreateNoPixelsException();
    }

    /// <summary>How much a value changes from this pixel to the pixel to the right. Only in the fragment stage, and not on the CPU.</summary>
    /// <exception cref="NotSupportedException">It runs on the CPU, where there are no other pixels.</exception>
    [Hlsl("ddx")]
    public static Vector2 Ddx(Vector2 value)
    {
        throw CreateNoPixelsException();
    }

    /// <summary>How much a value changes from this pixel to the pixel to the right. Only in the fragment stage, and not on the CPU.</summary>
    /// <exception cref="NotSupportedException">It runs on the CPU, where there are no other pixels.</exception>
    [Hlsl("ddx")]
    public static Vector3 Ddx(Vector3 value)
    {
        throw CreateNoPixelsException();
    }

    /// <summary>How much a value changes from this pixel to the pixel to the right. Only in the fragment stage, and not on the CPU.</summary>
    /// <exception cref="NotSupportedException">It runs on the CPU, where there are no other pixels.</exception>
    [Hlsl("ddx")]
    public static Vector4 Ddx(Vector4 value)
    {
        throw CreateNoPixelsException();
    }

    /// <summary>How much a value changes from this pixel to the pixel below. Only in the fragment stage, and not on the CPU.</summary>
    /// <exception cref="NotSupportedException">It runs on the CPU, where there are no other pixels.</exception>
    [Hlsl("ddy")]
    public static float Ddy(float value)
    {
        throw CreateNoPixelsException();
    }

    /// <summary>How much a value changes from this pixel to the pixel below. Only in the fragment stage, and not on the CPU.</summary>
    /// <exception cref="NotSupportedException">It runs on the CPU, where there are no other pixels.</exception>
    [Hlsl("ddy")]
    public static Vector2 Ddy(Vector2 value)
    {
        throw CreateNoPixelsException();
    }

    /// <summary>How much a value changes from this pixel to the pixel below. Only in the fragment stage, and not on the CPU.</summary>
    /// <exception cref="NotSupportedException">It runs on the CPU, where there are no other pixels.</exception>
    [Hlsl("ddy")]
    public static Vector3 Ddy(Vector3 value)
    {
        throw CreateNoPixelsException();
    }

    /// <summary>How much a value changes from this pixel to the pixel below. Only in the fragment stage, and not on the CPU.</summary>
    /// <exception cref="NotSupportedException">It runs on the CPU, where there are no other pixels.</exception>
    [Hlsl("ddy")]
    public static Vector4 Ddy(Vector4 value)
    {
        throw CreateNoPixelsException();
    }

    /// <summary>
    ///     Draws nothing for this pixel, and leaves what's behind it. Only in the fragment stage.
    /// </summary>
    /// <exception cref="PixelDiscardedException">It runs on the CPU.</exception>
    [DoesNotReturn]
    public static void Discard()
    {
        throw new PixelDiscardedException();
    }

    private static NotSupportedException CreateNoPixelsException()
    {
        return new NotSupportedException("Ddx and Ddy compare pixels that are next to each other, and on the CPU a shader runs for one. Test the functions that don't use them.");
    }

    private static float SmoothStepCore(float amount)
    {
        return amount * amount * (3 - (2 * amount));
    }
}
