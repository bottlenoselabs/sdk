// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Makes linear colors sRGB, which is what the screen expects in most windows
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class LinearToSRGBShader(StorageTexture2D picture, WritableTexture2D result) : Shader
{
    // Close to the exact curve of sRGB
    private const float Gamma = 2.2f;

    // Runs once for each pixel
    [ThreadsPerGroup(8, 8)]
    public void ComputeMain([ThreadId] UInt2 id)
    {
        var color = picture.Read(id).XYZ;
        var encodedColor = Pow(Abs(color), new Vector3(1 / Gamma));
        result.Write(id, new Vector4(encodedColor, 1));
    }
}
