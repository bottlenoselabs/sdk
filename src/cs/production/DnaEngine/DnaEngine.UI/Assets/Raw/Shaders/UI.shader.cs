// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../UIUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

namespace bottlenoselabs.DnaEngine.UI;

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
        var positionChangeAcross = Abs(Ddx(input.FromCenter));
        var positionChangeDown = Abs(Ddy(input.FromCenter));
        var positionChange = positionChangeAcross + positionChangeDown;
        var unitsPerPixel = Max((positionChange.X + positionChange.Y) / 2, 0.0001f);

        var fill = input.Fill * image.Sample(input.TexCoord);
        return Shade(input.FromCenter, input.HalfSize, input.Shape, fill, input.Border, input.InnerGlowColor, input.InnerGlow, unitsPerPixel);
    }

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

        var coverage = Saturate(0.5f - (distance / unitsPerPixel));
        var borderStrength = Saturate(borderWidth / unitsPerPixel);
        var distanceFromBorderInside = distance + borderWidth;
        var borderCoverage = Saturate((distanceFromBorderInside / unitsPerPixel) + 0.5f);
        var inBorder = borderCoverage * borderStrength;

        var innerGlowStrength = Saturate(innerGlowReach / unitsPerPixel);
        var innerGlowReached = Saturate(-distance / Max(innerGlowReach, 0.0001f));
        var innerGlowFade = 1 - innerGlowReached;
        var inInnerGlow = innerGlowFade * innerGlowFade * innerGlowStrength;

        var fillPremultiplied = Premultiply(fill, 1);
        var innerGlowPremultiplied = Premultiply(innerGlowColor, 1);
        var borderPremultiplied = Premultiply(border, 1);
        var glowingFill = Lerp(fillPremultiplied, innerGlowPremultiplied, inInnerGlow);
        var color = Lerp(glowingFill, borderPremultiplied, inBorder);
        var box = color * coverage;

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

    public static float BoxDistance(
        Vector2 fromCenter,
        Vector2 halfSize,
        float cornerRadius,
        float cornerCut)
    {
        var inQuarter = Abs(fromCenter);
        var fromCornerCircle = inQuarter - halfSize + new Vector2(cornerRadius, cornerRadius);
        var outsideCircle = Max(fromCornerCircle, Vector2.Zero);
        var insideDistance = Min(Max(fromCornerCircle.X, fromCornerCircle.Y), 0);
        var roundedDistance = Length(outsideCircle) + insideDistance - cornerRadius;

        var cutLine = halfSize.X + halfSize.Y - cornerCut;
        var cutDistance = (inQuarter.X + inQuarter.Y - cutLine) * 0.70710677f;

        return Max(roundedDistance, cutDistance);
    }

    private static Vector4 Premultiply(Vector4 color, float coverage)
    {
        var alpha = color.W * coverage;
        return new Vector4(color.XYZ * alpha, alpha);
    }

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
