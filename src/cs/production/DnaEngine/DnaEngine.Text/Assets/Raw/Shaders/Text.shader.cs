// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../TextUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

namespace bottlenoselabs.DnaEngine.Text;

internal sealed class TextShader(
    [VertexUniforms] TextVertexUniforms placement,
    [FragmentUniforms] TextFragmentUniforms style,
    Texture2D atlas) : Shader
{
    public Varyings VertexMain(Vertex vertex)
    {
        Varyings output;
        output.TexCoord = vertex.TexCoord;
        output.Position = Vector4.Transform(new Vector4(vertex.Position, 0, 1), placement.Transform);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var texCoordChangeAcross = Abs(Ddx(input.TexCoord));
        var texCoordChangeDown = Abs(Ddy(input.TexCoord));
        var texCoordChange = texCoordChangeAcross + texCoordChangeDown;
        var atlasPixelsPerScreenPixel = texCoordChange * style.AtlasSize;
        var averageAtlasPixelsPerScreenPixel = (atlasPixelsPerScreenPixel.X + atlasPixelsPerScreenPixel.Y) / 2;

        var distances = atlas.Sample(input.TexCoord);
        return Shade(distances, averageAtlasPixelsPerScreenPixel);
    }

    public Vector4 Shade(Vector4 distances, float atlasPixelsPerScreenPixel)
    {
        var sharpDistance = (Median(distances.X, distances.Y, distances.Z) - 0.5f) * style.DistanceRange;
        var plainDistance = (distances.W - 0.5f) * style.DistanceRange;

        var edgeWidth = Clamp(atlasPixelsPerScreenPixel, 0.001f, style.DistanceRange);

        if (style.IsShadow != 0)
        {
            var shadowEdgeWidth = Max(edgeWidth, style.Softness);
            var shadowCoverage = Coverage(plainDistance + style.OutlineWidth, shadowEdgeWidth);
            return Premultiply(style.Color, shadowCoverage);
        }

        var fill = Premultiply(style.Color, Coverage(sharpDistance, edgeWidth));
        var outline = Premultiply(style.OutlineColor, Coverage(sharpDistance + style.OutlineWidth, edgeWidth));
        var fillOverOutline = fill + (outline * (1 - fill.W));
        return fillOverOutline;
    }

    private static float Coverage(float distance, float edgeWidth)
    {
        return Saturate((distance / edgeWidth) + 0.5f);
    }

    private static Vector4 Premultiply(Vector4 color, float coverage)
    {
        var alpha = color.W * coverage;
        return new Vector4(color.XYZ * alpha, alpha);
    }

    private static float Median(
        float first,
        float second,
        float third)
    {
        var lower = Min(first, second);
        var higher = Max(first, second);
        return Max(lower, Min(higher, third));
    }

    internal record struct Vertex(
        Vector2 Position,
        Vector2 TexCoord);

    internal struct Varyings
    {
        public Vector2 TexCoord;

        [Position]
        public Vector4 Position;
    }
}
