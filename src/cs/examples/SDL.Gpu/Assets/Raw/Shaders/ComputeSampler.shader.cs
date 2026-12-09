// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class ComputeSamplerShader(
    [ComputeUniforms] Vector2 imageSize,
    Texture2D image,
    WritableTexture2D result) : Shader
{
    private const float Scale = 4;

    [ThreadsPerGroup(8, 8)]
    public void ComputeMain([ThreadId] UInt2 id)
    {
        var pixelCenter = new Vector2(id.X, id.Y) + new Vector2(0.5f);
        var imagePosition = pixelCenter / Scale;
        var texCoord = imagePosition / imageSize;

        var color = image.SampleLevel(texCoord, 0);
        result.Write(id, color);
    }
}
