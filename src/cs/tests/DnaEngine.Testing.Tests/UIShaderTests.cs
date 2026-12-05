// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.UI;

namespace bottlenoselabs.DnaEngine.Testing.Tests;

/// <summary>
///     The shader that draws the boxes of game UIs, on the CPU: from a place in a box to the color of its pixel.
/// </summary>
public sealed class UIShaderTests
{
    // A box 100 wide and 50 tall
    private static readonly Vector2 HalfSize = new(50, 25);
    private static readonly Vector4 White = Vector4.One;
    private static readonly Vector4 Red = new(1, 0, 0, 1);

    [Theory]
    // Inside, on the edge, and outside: negative inside
    [InlineData(0, 0, -25)]
    [InlineData(50, 0, 0)]
    [InlineData(60, 0, 10)]
    [InlineData(0, -30, 5)]
    // Past a square corner, as far as from the corner
    [InlineData(53, 29, 5)]
    public void TheDistanceIsFromTheBoxsEdge(
        float x,
        float y,
        float distance)
    {
        Assert.Equal(distance, UIShader.BoxDistance(new Vector2(x, y), HalfSize, 0, 0), 0.001f);
    }

    [Fact]
    public void RoundedCornersAreCirclesInsideTheCorner()
    {
        // The corner's circle has its center 10 in from each edge, so the box's corner is 10 √2 from it, and that less 10 from the circle
        var atCorner = UIShader.BoxDistance(HalfSize, HalfSize, 10, 0);
        var onCircle = UIShader.BoxDistance(HalfSize - new Vector2(10) + (new Vector2(10) / MathF.Sqrt(2)), HalfSize, 10, 0);

        Assert.Equal((10 * MathF.Sqrt(2)) - 10, atCorner, 0.001f);
        Assert.Equal(0, onCircle, 0.001f);
    }

    [Fact]
    public void CutCornersAreCutAt45Degrees()
    {
        // The cut goes from 10 along one edge to 10 along the other, so the corner is half of 10 √2 outside it
        var atCorner = UIShader.BoxDistance(HalfSize, HalfSize, 0, 10);
        var onCut = UIShader.BoxDistance(HalfSize - new Vector2(5), HalfSize, 0, 10);

        Assert.Equal(10 / MathF.Sqrt(2), atCorner, 0.001f);
        Assert.Equal(0, onCut, 0.001f);
    }

    [Theory]
    // Inside, outside, and on the edge, which fades over a pixel
    [InlineData(0, 1)]
    [InlineData(60, 0)]
    [InlineData(50, 0.5f)]
    [InlineData(49.75f, 0.75f)]
    public void TheFillCoversPixelsByTheirDistance(float x, float coverage)
    {
        var color = Shade(new Vector2(x, 0), Vector4.Zero, unitsPerPixel: 1);

        AssertEqual(White * coverage, color);
    }

    [Fact]
    public void TheEdgeFadesOverOnePixelOfTheScreenWhateverItsSize()
    {
        // A pixel that covers 4 units, as when the panel is far away
        var color = Shade(new Vector2(49, 0), Vector4.Zero, unitsPerPixel: 4);

        AssertEqual(White * 0.75f, color);
    }

    [Theory]
    // Within the border's 4 units from the edge, and past them
    [InlineData(48, 1)]
    [InlineData(46, 0.5f)]
    [InlineData(40, 0)]
    public void TheBorderIsInsideTheEdge(float x, float inBorder)
    {
        var color = Shade(new Vector2(x, 0), new Vector4(0, 0, 4, 0), unitsPerPixel: 1);

        AssertEqual(Vector4.Lerp(White, Red, inBorder), color);
    }

    [Fact]
    public void TheGlowFadesOutFromTheEdge()
    {
        var shape = new Vector4(0, 0, 0, 20);

        var near = Shade(new Vector2(55, 0), shape, unitsPerPixel: 1);
        var far = Shade(new Vector2(65, 0), shape, unitsPerPixel: 1);
        var past = Shade(new Vector2(71, 0), shape, unitsPerPixel: 1);

        Assert.InRange(far.W, 0.01f, near.W - 0.01f);
        Assert.Equal(0, past.W);
    }

    [Fact]
    public void WithoutAGlowNothingIsOutside()
    {
        var color = Shade(new Vector2(55, 0), Vector4.Zero, unitsPerPixel: 1);

        AssertEqual(Vector4.Zero, color);
    }

    [Theory]
    // How far in from the edge, and how much of the glow there is: it fades in squared, from 1 at the edge to 0 as far as it reaches
    [InlineData(1, 0.9025f)]
    [InlineData(10, 0.25f)]
    [InlineData(20, 0)]
    [InlineData(50, 0)]
    public void TheInnerGlowFadesInFromTheEdge(float distanceIn, float inGlow)
    {
        // A vignette: a transparent box that glows red inside its edge, 20 units in
        var fromCenter = new Vector2(HalfSize.X - distanceIn, 0);

        var color = UIShader.Shade(fromCenter, HalfSize, Vector4.Zero, Vector4.Zero, Vector4.Zero, Red, 20, 0.0001f);

        AssertEqual(Red * inGlow, color);
    }

    [Fact]
    public void VerticesAreWhereTheTransformPutsThem()
    {
        var transform = Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(10, 20, 0);
        var shader = new UIShader(new UIVertexUniforms(transform), new Texture2D(1, 1, [Vector4.One]));
        var vertex = new UIShader.Vertex(new Vector2(3, 4), new Vector2(-1, 1), HalfSize, Vector4.Zero, White, Red, new Vector2(0.25f, 0.75f), 0, Vector4.Zero);

        var output = shader.VertexMain(vertex);

        AssertEqual(new Vector4(16, 28, 0, 1), output.Position);
        Assert.Equal(new Vector2(-1, 1), output.FromCenter);
        Assert.Equal(new Vector2(0.25f, 0.75f), output.TexCoord);
    }

    // A white box with a red border, if it has one
    private static Vector4 Shade(
        Vector2 fromCenter,
        Vector4 shape,
        float unitsPerPixel)
    {
        return UIShader.Shade(fromCenter, HalfSize, shape, White, Red, Vector4.Zero, 0, unitsPerPixel);
    }

    private static void AssertEqual(Vector4 expected, Vector4 actual)
    {
        Assert.True(Vector4.Distance(expected, actual) < 0.0001f, $"Expected {expected}, and it's {actual}");
    }
}
