// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// As ToneMapReinhard, but by how bright a pixel is and not for each color, so the colors stay the same
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class ToneMapExtendedReinhardLuminanceShader(StorageTexture2D picture, WritableTexture2D result) : Shader
{
    // This and everything brighter becomes white
    private const float WhiteLuminance = 662;

    // How bright red, green and blue look
    private static readonly Vector3 LuminanceWeights = new(0.2126f, 0.7152f, 0.0722f);

    // Runs once for each pixel
    [ThreadsPerGroup(8, 8)]
    public void ComputeMain([ThreadId] UInt2 id)
    {
        var color = picture.Read(id).XYZ;
        var luminance = Vector3.Dot(color, LuminanceWeights);
        var whitePart = luminance / (WhiteLuminance * WhiteLuminance);
        var scale = (1 + whitePart) / (1 + luminance);
        result.Write(id, new Vector4(color * scale, 1));
    }
}
