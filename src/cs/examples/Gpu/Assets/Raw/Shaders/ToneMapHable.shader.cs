// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// A curve by John Hable, which looks like film: the dark colors keep their contrast
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class ToneMapHableShader(StorageTexture2D picture, WritableTexture2D result) : Shader
{
    private const float Exposure = 2;

    // This and everything brighter becomes white
    private const float White = 11.2f;

    // The shape of the curve
    private const float ShoulderStrength = 0.15f;
    private const float LinearStrength = 0.5f;
    private const float LinearAngle = 0.1f;
    private const float ToeStrength = 0.2f;
    private const float ToeNumerator = 0.02f;
    private const float ToeDenominator = 0.3f;

    // Runs once for each pixel
    [ThreadsPerGroup(8, 8)]
    public void ComputeMain([ThreadId] UInt2 id)
    {
        var color = picture.Read(id).XYZ;
        var curveColor = GetCurve(color * Exposure);
        var curveWhite = GetCurve(new Vector3(White));
        result.Write(id, new Vector4(curveColor / curveWhite, 1));
    }

    private static Vector3 GetCurve(Vector3 value)
    {
        var shoulder = value * ShoulderStrength;
        var numeratorSlope = shoulder + new Vector3(LinearAngle * LinearStrength);
        var denominatorSlope = shoulder + new Vector3(LinearStrength);
        var numerator = (value * numeratorSlope) + new Vector3(ToeStrength * ToeNumerator);
        var denominator = (value * denominatorSlope) + new Vector3(ToeStrength * ToeDenominator);
        return (numerator / denominator) - new Vector3(ToeNumerator / ToeDenominator);
    }
}
