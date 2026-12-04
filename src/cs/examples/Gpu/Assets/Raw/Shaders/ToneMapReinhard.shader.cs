// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Makes bright colors darker, so that none is brighter than white. This is the simplest way
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class ToneMapReinhardShader(StorageTexture2D picture, WritableTexture2D result) : Shader
{
    // Runs once for each pixel
    [ThreadsPerGroup(8, 8)]
    public void ComputeMain([ThreadId] UInt2 id)
    {
        var color = picture.Read(id).XYZ;
        var mappedColor = color / (Vector3.One + color);
        result.Write(id, new Vector4(mappedColor, 1));
    }
}
