// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Draws the boxes of game UIs: rectangles with rounded or cut corners, borders, glows and images. Assetyard cooks it to UI.shader, which
// is committed: cook it again after a change, as CONTRIBUTING.md says
#:project ../../../../../Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../UIUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

namespace bottlenoselabs.DnaEngine.UI;

// Each box is drawn in a rectangle a little bigger than itself, for its glow and its smooth edge. The shape is a signed distance from
// the box's edge, in the panel's units, which is negative inside it, so it's sharp at any size and angle
internal sealed class UIShader(
    [VertexUniforms] UIVertexUniforms placement,
    Texture2D image) : Shader
{
    public Varyings VertexMain(Vertex vertex)
    {
        Varyings output;
        output.FromCenter = vertex.FromCenter;
        output.HalfSize = vertex.HalfSize;
        output.Shape = vertex.Shape;
        output.Fill = vertex.Fill;
        output.Border = vertex.Border;
        output.TexCoord = vertex.TexCoord;
        output.InnerGlow = vertex.InnerGlow;
        output.InnerGlowColor = vertex.InnerGlowColor;
        output.Position = Vector4.Transform(new Vector4(vertex.Position, 0, 1), placement.Transform);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        // How many of the panel's units one pixel of the screen covers, which changes with the panel's size and angle
        var positionChangeAcross = Abs(Ddx(input.FromCenter));
        var positionChangeDown = Abs(Ddy(input.FromCenter));
        var positionChange = positionChangeAcross + positionChangeDown;
        var unitsPerPixel = Max((positionChange.X + positionChange.Y) / 2, 0.0001f);

        var fill = input.Fill * image.Sample(input.TexCoord);
        return Shade(input.FromCenter, input.HalfSize, input.Shape, fill, input.Border, input.InnerGlowColor, input.InnerGlow, unitsPerPixel);
    }

    // The color of a pixel, premultiplied by its alpha, at a place from the box's center. Shape has its corner radius, corner cut, border
    // width and glow
    public static Vector4 Shade(
        Vector2 fromCenter,
        Vector2 halfSize,
        Vector4 shape,
        Vector4 fill,
        Vector4 border,
        Vector4 innerGlowColor,
        float innerGlowReach,
        float unitsPerPixel)
    {
        var cornerRadius = shape.X;
        var cornerCut = shape.Y;
        var borderWidth = shape.Z;
        var glow = shape.W;
        var distance = BoxDistance(fromCenter, halfSize, cornerRadius, cornerCut);

        // The edge fades over one pixel of the screen, and so does a border thinner than a pixel
        var coverage = Saturate(0.5f - (distance / unitsPerPixel));
        var borderStrength = Saturate(borderWidth / unitsPerPixel);
        var distanceFromBorderInside = distance + borderWidth;
        var borderCoverage = Saturate((distanceFromBorderInside / unitsPerPixel) + 0.5f);
        var inBorder = borderCoverage * borderStrength;

        // The inner glow fades in from the edge, over the fill
        var innerGlowStrength = Saturate(innerGlowReach / unitsPerPixel);
        var innerGlowReached = Saturate(-distance / Max(innerGlowReach, 0.0001f));
        var innerGlowFade = 1 - innerGlowReached;
        var inInnerGlow = innerGlowFade * innerGlowFade * innerGlowStrength;

        // Mixed premultiplied, so a transparent fill doesn't darken what it's mixed with
        var fillPremultiplied = Premultiply(fill, 1);
        var innerGlowPremultiplied = Premultiply(innerGlowColor, 1);
        var borderPremultiplied = Premultiply(border, 1);
        var glowingFill = Lerp(fillPremultiplied, innerGlowPremultiplied, inInnerGlow);
        var color = Lerp(glowingFill, borderPremultiplied, inBorder);
        var box = color * coverage;

        // The glow fades out from the edge, in the border's color, or the fill's without a border
        var glowColor = Lerp(fill, border, borderStrength);
        var glowStrength = Saturate(glow / unitsPerPixel);
        var glowReached = Saturate(distance / Max(glow, 0.0001f));
        var glowFade = 1 - glowReached;
        var glowFadeSquared = glowFade * glowFade;
        var outsideBox = 1 - coverage;
        var glowCoverage = glowFadeSquared * outsideBox * glowStrength * 0.6f;
        var glowBehind = Premultiply(glowColor, glowCoverage);

        return box + (glowBehind * (1 - box.W));
    }

    // The distance from a box's edge, negative inside it, with its corners rounded by the radius, then cut off by the cut at 45 degrees
    public static float BoxDistance(
        Vector2 fromCenter,
        Vector2 halfSize,
        float cornerRadius,
        float cornerCut)
    {
        // A box is the same in each quarter, so only the top right one is needed. In it, the rounded corner is a circle around a point
        // inside the box, which the box's edges are the radius from
        var inQuarter = Abs(fromCenter);
        var fromCornerCircle = inQuarter - halfSize + new Vector2(cornerRadius, cornerRadius);
        var outsideCircle = Max(fromCornerCircle, Vector2.Zero);
        var insideDistance = Min(Max(fromCornerCircle.X, fromCornerCircle.Y), 0);
        var roundedDistance = Length(outsideCircle) + insideDistance - cornerRadius;

        // The cut is a line across the corner, where x + y is the same everywhere. Its distance divides by the length of (1, 1)
        var cutLine = halfSize.X + halfSize.Y - cornerCut;
        var cutDistance = (inQuarter.X + inQuarter.Y - cutLine) * 0.70710677f;

        return Max(roundedDistance, cutDistance);
    }

    private static Vector4 Premultiply(Vector4 color, float coverage)
    {
        var alpha = color.W * coverage;
        return new Vector4(color.XYZ * alpha, alpha);
    }

    // UIVertex's fields
    internal record struct Vertex(
        Vector2 Position,
        Vector2 FromCenter,
        Vector2 HalfSize,
        Vector4 Shape,
        Vector4 Fill,
        Vector4 Border,
        Vector2 TexCoord,
        float InnerGlow,
        Vector4 InnerGlowColor);

    // From the vertex shader to the fragment shader
    internal struct Varyings
    {
        public Vector2 FromCenter;
        public Vector2 HalfSize;
        public Vector4 Shape;
        public Vector4 Fill;
        public Vector4 Border;
        public Vector2 TexCoord;
        public float InnerGlow;
        public Vector4 InnerGlowColor;

        [Position]
        public Vector4 Position;
    }
}
