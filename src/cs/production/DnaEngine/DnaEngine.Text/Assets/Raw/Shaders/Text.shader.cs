// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Draws texts with fonts' atlases of multi-channel signed distance fields. Assetyard cooks it to Text.shader, which is committed: cook
// it again after a change, as CONTRIBUTING.md says
#:project ../../../../../Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../TextUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

namespace bottlenoselabs.DnaEngine.Text;

// Each pixel of the atlas has two distances to the glyph's edge: the median of red, green and blue, which keeps corners sharp, and
// alpha, which rounds them but is right farther from the edge. Both are 0.5 on the edge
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
        // How many pixels of the atlas one pixel of the screen covers, across and down, which changes with the text's size and angle
        var texCoordChangeAcross = Abs(Ddx(input.TexCoord));
        var texCoordChangeDown = Abs(Ddy(input.TexCoord));
        var texCoordChange = texCoordChangeAcross + texCoordChangeDown;
        var atlasPixelsPerScreenPixel = texCoordChange * style.AtlasSize;
        var averageAtlasPixelsPerScreenPixel = (atlasPixelsPerScreenPixel.X + atlasPixelsPerScreenPixel.Y) / 2;

        var distances = atlas.Sample(input.TexCoord);
        return Shade(distances, averageAtlasPixelsPerScreenPixel);
    }

    // The color of a pixel, premultiplied by its alpha, from the atlas's distances there
    public Vector4 Shade(Vector4 distances, float atlasPixelsPerScreenPixel)
    {
        // In pixels of the atlas, and positive inside the glyph
        var sharpDistance = (Median(distances.X, distances.Y, distances.Z) - 0.5f) * style.DistanceRange;
        var plainDistance = (distances.W - 0.5f) * style.DistanceRange;

        // The edge fades over one pixel of the screen, so it's smooth without being blurred. Small text has the atlas's distances on
        // fewer pixels, so it can't fade over more than all of them
        var edgeWidth = Clamp(atlasPixelsPerScreenPixel, 0.001f, style.DistanceRange);

        if (style.IsShadow != 0)
        {
            // Under the outline too, and soft with the plain distance, which is right where the edge fades out
            var shadowEdgeWidth = Max(edgeWidth, style.Softness);
            var shadowCoverage = Coverage(plainDistance + style.OutlineWidth, shadowEdgeWidth);
            return Premultiply(style.Color, shadowCoverage);
        }

        var fill = Premultiply(style.Color, Coverage(sharpDistance, edgeWidth));
        var outline = Premultiply(style.OutlineColor, Coverage(sharpDistance + style.OutlineWidth, edgeWidth));
        var fillOverOutline = fill + (outline * (1 - fill.W));
        return fillOverOutline;
    }

    // How much of the pixel is inside an edge that fades over the width, from 0 to 1
    private static float Coverage(float distance, float edgeWidth)
    {
        return Saturate((distance / edgeWidth) + 0.5f);
    }

    private static Vector4 Premultiply(Vector4 color, float coverage)
    {
        var alpha = color.W * coverage;
        return new Vector4(color.XYZ * alpha, alpha);
    }

    // The middle one of three numbers
    private static float Median(
        float first,
        float second,
        float third)
    {
        var lower = Min(first, second);
        var higher = Max(first, second);
        return Max(lower, Min(higher, third));
    }

    // TextVertex's fields
    internal record struct Vertex(
        Vector2 Position,
        Vector2 TexCoord);

    // From the vertex shader to the fragment shader
    internal struct Varyings
    {
        public Vector2 TexCoord;

        [Position]
        public Vector4 Position;
    }
}
