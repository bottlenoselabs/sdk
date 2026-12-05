// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Writes a gradient whose colors change over time
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../GradientUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using Examples.SDL.Gpu;

internal sealed class ComputeUniformsShader(
    [ComputeUniforms] GradientUniforms uniforms,
    WritableTexture2D result) : Shader
{
    // Runs once for each pixel
    [ThreadsPerGroup(8, 8)]
    public void ComputeMain([ThreadId] UInt2 id)
    {
        var texCoord = new Vector2(id.X, id.Y) / uniforms.TextureSize;

        // Red, green and blue go up and down at the same speed, but not at the same time
        var startAngles = new Vector3(0, 2, 4);
        var positionAngles = new Vector3(texCoord.X, texCoord.Y, texCoord.X);
        var angles = new Vector3(uniforms.Time) + positionAngles + startAngles;

        // From -1 to 1, to 0 to 1
        var color = (Cos(angles) * 0.5f) + new Vector3(0.5f);
        result.Write(id, new Vector4(color, 1));
    }
}
