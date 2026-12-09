// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class ToneMapExtendedReinhardLuminanceShader(StorageTexture2D picture, WritableTexture2D result) : Shader
{
    private const float WhiteLuminance = 662;

    private static readonly Vector3 LuminanceWeights = new(0.2126f, 0.7152f, 0.0722f);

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
