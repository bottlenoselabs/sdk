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

    [Fact]
    public void TexturesGiveTheNearestPixelOrAMix()
    {
        // 0 1
        // 2 4
        Vector4[] pixels = [Vector4.Zero, Vector4.One, new(2), new(4)];
        var center = new Vector2(0.5f);
        var topLeftPixel = new Vector2(0.25f);

        var nearest = new Texture2D(2, 2, pixels);
        Assert.Equal(Vector4.Zero, nearest.Sample(new Vector2(0.49f)));
        Assert.Equal(new Vector4(4), nearest.Sample(new Vector2(0.51f)));
        Assert.Equal(new Vector4(4), nearest.Sample(new Vector2(-0.01f)));
        Assert.Equal(Vector4.One, nearest.Sample(new Vector2(-1.25f, 2.25f)));

        var linear = new Texture2D(2, 2, pixels) { IsLinear = true };
        Assert.Equal(Vector4.Zero, linear.Sample(topLeftPixel));
        Assert.Equal(new Vector4(1.75f), linear.Sample(center));
        Assert.Equal(new Vector4(1.75f), linear.Sample(Vector2.Zero));

        var clamped = new Texture2D(2, 2, pixels) { IsLinear = true, IsClamped = true };
        Assert.Equal(Vector4.Zero, clamped.Sample(Vector2.Zero));
        Assert.Equal(new Vector4(4), clamped.Sample(new Vector2(9)));
        Assert.Equal(new Vector4(1.75f), clamped.SampleLevel(center, 0));
    }

    [Fact]
    public void ATextureHasAsManyPixelsAsItsSize()
    {
        Assert.Throws<ArgumentException>(() => new Texture2D(2, 2, new Vector4[3]));
    }

    [Fact]
    public void ATextureArrayGivesOneOfItsLayers()
    {
        var first = new Texture2D(2, 1, [Vector4.Zero, Vector4.One]) { IsLinear = true, IsClamped = true };
        var second = new Texture2D(2, 1, [new(2), new(3)]);
        var layers = new Texture2DArray(first, second);
        Assert.Equal(new Vector4(0.5f), layers.Sample(new Vector2(0.5f), 0));
        Assert.Equal(new Vector4(3), layers.Sample(new Vector2(0.5f), 1));
        Assert.Equal(new Vector4(3), layers.SampleLevel(new Vector2(0.5f), 9, 0));
        Assert.Throws<ArgumentException>(() => new Texture2DArray());
        Assert.Throws<ArgumentException>(() => new Texture2DArray(first, new Texture2D(1, 1, [Vector4.Zero])));
    }

    // The position is the first pixel, at the top left as Direct3D, Vulkan and Metal have it for each side
    [Theory]
    [InlineData(0, 1, 0.5f, 0.5f)]
    [InlineData(1, -1, 0.5f, -0.5f)]
    [InlineData(2, -0.5f, 1, -0.5f)]
    [InlineData(3, -0.5f, -1, 0.5f)]
    [InlineData(4, -0.5f, 0.5f, 1)]
    [InlineData(5, 0.5f, 0.5f, -1)]
    public void ATextureCubeGivesWhatIsInADirection(
        int side,
        float x,
        float y,
        float z)
    {
        // Each pixel has the side, and where it is there
        var sides = Enumerable.Range(0, 6)
            .Select(i => new Texture2D(2, 2, [new(i, 0, 0, 1), new(i, 1, 0, 1), new(i, 0, 1, 1), new(i, 1, 1, 1)]))
            .ToArray();
        var cube = new TextureCube(sides);
        var direction = new Vector3(x, y, z);
        Assert.Equal(new Vector4(side, 0, 0, 1), cube.Sample(direction));
        Assert.Equal(new Vector4(side, 0, 0, 1), cube.SampleLevel(direction * 20, 0));

        // The opposite corner of the side
        var sideDirection = new Vector3(MathF.Truncate(x), MathF.Truncate(y), MathF.Truncate(z));
        Assert.Equal(new Vector4(side, 1, 1, 1), cube.Sample((sideDirection * 2) - direction));
    }

    [Fact]
    public void ATextureCubeHasSixSquares()
    {
        var square = new Texture2D(1, 1, [Vector4.Zero]);
        var wide = new Texture2D(2, 1, new Vector4[2]);
        Assert.Throws<ArgumentException>(() => new TextureCube(square));
        Assert.Throws<ArgumentException>(() => new TextureCube(wide, wide, wide, wide, wide, wide));
        Assert.Throws<ArgumentException>(() => new TextureCube(square, square, square, square, square, wide));
    }

    [Fact]
    public void WholeNumbersHaveAnIndex()
    {
        var value = new UInt4(5, 6, 7, 8);
        Assert.Equal([5u, 6u, 7u, 8u], Enumerable.Range(0, 4).Select(i => value[i]));
        Assert.Throws<ArgumentOutOfRangeException>(() => value[4]);

        var pair = new UInt2(5, 6);
        Assert.Equal([5u, 6u], Enumerable.Range(0, 2).Select(i => pair[i]));
        Assert.Throws<ArgumentOutOfRangeException>(() => pair[2]);
    }

    [Fact]
    public void AStorageTextureGivesItsPixels()
    {
        var texture = new StorageTexture2D(2, 2, [new(0), new(1), new(2), new(3)]);
        Assert.Equal(new Vector4(1), texture.Read(new UInt2(1, 0)));
        Assert.Equal(new Vector4(2), texture.Read(new UInt2(0, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => texture.Read(new UInt2(2, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => texture.Read(new UInt2(0, 2)));
        Assert.Throws<ArgumentException>(() => new StorageTexture2D(2, 2, [Vector4.Zero]));
    }

    [Fact]
    public void AWritableTextureKeepsItsPixels()
    {
        var texture = new WritableTexture2D(3, 2);
        texture.Write(new UInt2(2, 1), Vector4.One);
        Assert.Equal(Vector4.One, texture.GetPixel(new UInt2(2, 1)));
        Assert.Equal(Vector4.Zero, texture.GetPixel(new UInt2(1, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => texture.Write(new UInt2(3, 0), Vector4.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => texture.Write(new UInt2(0, 2), Vector4.One));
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
