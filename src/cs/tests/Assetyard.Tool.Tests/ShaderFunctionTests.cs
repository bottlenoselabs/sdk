// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

namespace bottlenoselabs.Assetyard.Tests;

/// <summary>
///     The functions of shaders, on the CPU: those for vectors give the same as the one for a number, for each of the values.
/// </summary>
public sealed class ShaderFunctionTests
{
    private static readonly Vector4 A = new(-1.75f, -0.25f, 0.5f, 2.25f);
    private static readonly Vector4 B = new(0.5f, -1, 3, 0.75f);

    [Fact]
    public void VectorsGiveTheSameAsNumbers()
    {
        Check(Shader.Abs, Shader.Abs, Shader.Abs, Shader.Abs);
        Check(Shader.Sin, Shader.Sin, Shader.Sin, Shader.Sin);
        Check(Shader.Cos, Shader.Cos, Shader.Cos, Shader.Cos);
        Check(Shader.Exp, Shader.Exp, Shader.Exp, Shader.Exp);
        Check(Shader.Floor, Shader.Floor, Shader.Floor, Shader.Floor);
        Check(Shader.Frac, Shader.Frac, Shader.Frac, Shader.Frac);
        Check(Shader.Saturate, Shader.Saturate, Shader.Saturate, Shader.Saturate);
        Check(x => Shader.Sqrt(Shader.Abs(x)), x => Shader.Sqrt(Shader.Abs(x)), x => Shader.Sqrt(Shader.Abs(x)), x => Shader.Sqrt(Shader.Abs(x)));
        Check(
            x => Shader.Pow(Shader.Abs(x), 2.2f),
            x => Shader.Pow(Shader.Abs(x), new Vector2(2.2f)),
            x => Shader.Pow(Shader.Abs(x), new Vector3(2.2f)),
            x => Shader.Pow(Shader.Abs(x), new Vector4(2.2f)));
    }

    [Fact]
    public void FunctionsGiveWhatHlslGives()
    {
        Assert.Equal(new Vector4(-1.75f, -1, 0.5f, 0.75f), Shader.Min(A, B));
        Assert.Equal(new Vector4(0.5f, -0.25f, 3, 2.25f), Shader.Max(A, B));
        Assert.Equal(new Vector4(-1, -0.25f, 0.5f, 1), Shader.Clamp(A, -Vector4.One, Vector4.One));
        Assert.Equal(3, Shader.Lerp(2, 4, 0.5f));
        Assert.Equal((0, 1, 1), (Shader.Step(1, 0.5f), Shader.Step(1, 1), Shader.Step(1, 2)));
        Assert.Equal((0, 0.5f, 1), (Shader.SmoothStep(1, 3, 0), Shader.SmoothStep(1, 3, 2), Shader.SmoothStep(1, 3, 4)));
    }

    private static void Check(
        Func<float, float> number,
        Func<Vector2, Vector2> vector2,
        Func<Vector3, Vector3> vector3,
        Func<Vector4, Vector4> vector4)
    {
        var expected = new Vector4(number(A.X), number(A.Y), number(A.Z), number(A.W));
        Assert.True((expected - vector4(A)).Length() < 0.0001f);
        Assert.True((expected.XYZ - vector3(A.XYZ)).Length() < 0.0001f);
        Assert.True((expected.XY - vector2(A.XY)).Length() < 0.0001f);
    }
}
