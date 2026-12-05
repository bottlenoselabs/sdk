// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// The curve of the film industry's Academy Color Encoding System, as Stephen Hill fitted it
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class ToneMapACESShader(StorageTexture2D picture, WritableTexture2D result) : Shader
{
    // From sRGB to the colors that the curve is for, and back. Each is a row of a matrix
    private static readonly Vector3 InputRed = new(0.59719f, 0.35458f, 0.04823f);
    private static readonly Vector3 InputGreen = new(0.07600f, 0.90834f, 0.01566f);
    private static readonly Vector3 InputBlue = new(0.02840f, 0.13383f, 0.83777f);
    private static readonly Vector3 OutputRed = new(1.60475f, -0.53108f, -0.07367f);
    private static readonly Vector3 OutputGreen = new(-0.10208f, 1.10813f, -0.00605f);
    private static readonly Vector3 OutputBlue = new(-0.00327f, -0.07276f, 1.07602f);

    // Runs once for each pixel
    [ThreadsPerGroup(8, 8)]
    public void ComputeMain([ThreadId] UInt2 id)
    {
        var color = picture.Read(id).XYZ;
        var inputColor = Convert(color, InputRed, InputGreen, InputBlue);
        var curveColor = GetCurve(inputColor);
        var mappedColor = Convert(curveColor, OutputRed, OutputGreen, OutputBlue);
        result.Write(id, new Vector4(mappedColor, 1));
    }

    // The same as a matrix with these rows
    private static Vector3 Convert(
        Vector3 color,
        Vector3 redRow,
        Vector3 greenRow,
        Vector3 blueRow)
    {
        var red = Vector3.Dot(redRow, color);
        var green = Vector3.Dot(greenRow, color);
        var blue = Vector3.Dot(blueRow, color);
        return new Vector3(red, green, blue);
    }

    private static Vector3 GetCurve(Vector3 value)
    {
        var numeratorSlope = value + new Vector3(0.0245786f);
        var denominatorSlope = (value * 0.983729f) + new Vector3(0.4329510f);
        var numerator = (value * numeratorSlope) - new Vector3(0.000090537f);
        var denominator = (value * denominatorSlope) + new Vector3(0.238081f);
        return numerator / denominator;
    }
}
