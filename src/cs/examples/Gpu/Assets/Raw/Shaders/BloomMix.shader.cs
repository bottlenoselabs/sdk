// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Mixes a picture with its glow. The vertex shader is in BloomDownsample.shader.cs
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include FullscreenVaryings.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class BloomMixShader(
    [FragmentUniforms] float weight,
    Texture2D picture,
    Texture2D glow) : Shader
{
    public Vector4 FragmentMain(FullscreenVaryings input)
    {
        var pictureColor = picture.Sample(input.TexCoord);
        var glowColor = glow.Sample(input.TexCoord);
        return Lerp(pictureColor, glowColor, weight);
    }
}
