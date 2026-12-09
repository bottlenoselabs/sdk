// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../ImGuiUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

namespace bottlenoselabs.DnaEngine.ImGui;

internal sealed class ImGuiShader(
    [VertexUniforms] ImGuiVertexUniforms window,
    [FragmentUniforms] ImGuiFragmentUniforms image,
    Texture2D texture) : Shader
{
    public Varyings VertexMain(Vertex vertex)
    {
        var position = (vertex.Position * window.Scale) + window.Translation;

        Varyings output;
        output.Color = vertex.Color;
        output.TexCoord = vertex.TexCoord;
        output.Position = new Vector4(position.X, -position.Y, 0, 1);
        return output;
    }

    public Vector4 FragmentMain(Varyings input)
    {
        var textureColor = texture.Sample(input.TexCoord);
        if (image.IsLinear != 0)
        {
            var srgbColor = ToSrgb(Saturate(textureColor.XYZ));
            textureColor = new Vector4(srgbColor, textureColor.W);
        }

        return input.Color * textureColor;
    }

    private static Vector3 ToSrgb(Vector3 linearColor)
    {
        var red = ToSrgb(linearColor.X);
        var green = ToSrgb(linearColor.Y);
        var blue = ToSrgb(linearColor.Z);
        return new Vector3(red, green, blue);
    }

    private static float ToSrgb(float linear)
    {
        var line = linear * 12.92f;
        var curve = (1.055f * Pow(linear, 1 / 2.4f)) - 0.055f;
        return linear <= 0.0031308f ? line : curve;
    }

    internal record struct Vertex(
        Vector2 Position,
        Vector2 TexCoord,
        Vector4 Color);

    internal struct Varyings
    {
        public Vector4 Color;

        public Vector2 TexCoord;

        [Position]
        public Vector4 Position;
    }
}
