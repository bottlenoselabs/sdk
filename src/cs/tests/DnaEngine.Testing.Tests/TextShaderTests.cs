// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     The shader that draws texts, on the CPU: from the distances in a font's atlas to the colors of pixels.
/// </summary>
public sealed class TextShaderTests
{
    // As in cooked fonts: the distance goes from 0 to 1 over 16 pixels of the atlas
    private const float DistanceRange = 16;

    private static readonly Vector4 White = Vector4.One;
    private static readonly Vector4 Red = new(1, 0, 0, 1);
    private static readonly Vector4 Blue = new(0, 0, 1, 1);

    [Theory]
    // Inside the glyph, outside it, and on its edge, which is half covered
    [InlineData(8, 1)]
    [InlineData(-8, 0)]
    [InlineData(0, 0.5f)]
    // Over one pixel of the screen, the edge goes from not covered to covered
    [InlineData(0.25f, 0.75f)]
    [InlineData(-0.25f, 0.25f)]
    [InlineData(0.5f, 1)]
    public void GlyphsCoverPixelsByTheirDistance(float distance, float coverage)
    {
        var shader = CreateShader(new TextFragmentUniforms(White, Vector4.Zero, new Vector2(256), DistanceRange, 0, 0, 0));

        var color = shader.Shade(ToDistances(distance), 1);

        AssertEqual(White * coverage, color);
    }

    [Fact]
    public void TheDistanceIsTheMedianOfRedGreenAndBlue()
    {
        var shader = CreateShader(new TextFragmentUniforms(White, Vector4.Zero, new Vector2(256), DistanceRange, 0, 0, 0));

        // Inside by the median, though red and alpha say outside
        var color = shader.Shade(new Vector4(0, 1, 0.75f, 0), 1);

        AssertEqual(White, color);
    }

    [Fact]
    public void SmallTextFadesOverAllOfTheDistance()
    {
        var shader = CreateShader(new TextFragmentUniforms(White, Vector4.Zero, new Vector2(256), DistanceRange, 0, 0, 0));

        // A hundred pixels of the atlas in one of the screen: the edge can't fade over more than the 16 that have distances
        var color = shader.Shade(ToDistances(4), 100);

        AssertEqual(White * 0.75f, color);
    }

    [Theory]
    // Outside the glyph, within the outline's 4 pixels, and outside both
    [InlineData(-2, 1)]
    [InlineData(-4, 0.5f)]
    [InlineData(-6, 0)]
    public void TheOutlineIsAroundTheGlyphs(float distance, float coverage)
    {
        var shader = CreateShader(new TextFragmentUniforms(White, Red, new Vector2(256), DistanceRange, 4, 0, 0));

        var color = shader.Shade(ToDistances(distance), 1);

        AssertEqual(Red * coverage, color);
    }

    [Fact]
    public void TheGlyphsAreOverTheirOutline()
    {
        var shader = CreateShader(new TextFragmentUniforms(White, Red, new Vector2(256), DistanceRange, 4, 0, 0));

        var inside = shader.Shade(ToDistances(2), 1);
        // On the edge, half of each
        var edge = shader.Shade(ToDistances(0), 1);

        AssertEqual(White, inside);
        AssertEqual(new Vector4(1, 0.5f, 0.5f, 1), edge);
    }

    [Theory]
    // Its edge fades over the 4 pixels of its softness, around the outline's edge
    [InlineData(-2, 0.5f)]
    [InlineData(-1, 0.75f)]
    [InlineData(0, 1)]
    [InlineData(-4, 0)]
    public void TheShadowIsSoftAndUnderTheOutline(float distance, float coverage)
    {
        var shader = CreateShader(new TextFragmentUniforms(Blue, Vector4.Zero, new Vector2(256), DistanceRange, 2, 4, 1));

        // The shadow has the plain distance, in alpha
        var plainDistance = ToDistances(distance).W;
        var color = shader.Shade(new Vector4(0, 0, 0, plainDistance), 1);

        AssertEqual(Blue * coverage, color);
    }

    [Fact]
    public void VerticesAreWhereTheTransformPutsThem()
    {
        var transform = Matrix4x4.CreateScale(48) * Matrix4x4.CreateTranslation(10, 20, 0);
        var shader = new TextShader(new TextVertexUniforms(transform), default, CreateAtlas());

        var output = shader.VertexMain(new TextShader.Vertex(new Vector2(1, 0.5f), new Vector2(0.25f, 0.75f)));

        AssertEqual(new Vector4(58, 44, 0, 1), output.Position);
        Assert.Equal(new Vector2(0.25f, 0.75f), output.TexCoord);
    }

    private static TextShader CreateShader(TextFragmentUniforms uniforms)
    {
        return new TextShader(new TextVertexUniforms(Matrix4x4.Identity), uniforms, CreateAtlas());
    }

    private static Texture2D CreateAtlas()
    {
        return new Texture2D(1, 1, [Vector4.Zero]);
    }

    // The atlas's four distances, for a distance in its pixels from the glyph's edge, positive inside
    private static Vector4 ToDistances(float distance)
    {
        var value = 0.5f + (distance / DistanceRange);
        return new Vector4(value);
    }

    private static void AssertEqual(Vector4 expected, Vector4 actual)
    {
        Assert.True(Vector4.Distance(expected, actual) < 0.0001f, $"Expected {expected}, and it's {actual}");
    }
}
