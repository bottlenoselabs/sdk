// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Makes linear colors what the screen expects in an HDR10 window: the color space BT.2020, in the encoding ST 2084 (PQ)
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class LinearToST2084Shader(StorageTexture2D picture, WritableTexture2D result) : Shader
{
    // How bright white is, and the brightest that ST 2084 can have, in nits
    private const float WhiteNits = 200;
    private const float MaxNits = 10000;

    // From sRGB to BT.2020. Each is a row of a matrix
    private static readonly Vector3 Red = new(0.627404f, 0.329282f, 0.0433136f);
    private static readonly Vector3 Green = new(0.0690974f, 0.91954f, 0.0113612f);
    private static readonly Vector3 Blue = new(0.0163916f, 0.0880132f, 0.895595f);

    // Runs once for each pixel
    [ThreadsPerGroup(8, 8)]
    public void ComputeMain([ThreadId] UInt2 id)
    {
        var color = picture.Read(id).XYZ;
        var wideColor = Convert(color, Red, Green, Blue);
        var encodedColor = Encode(wideColor * (WhiteNits / MaxNits));
        result.Write(id, new Vector4(encodedColor, 1));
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

    // The numbers are from the standard
    private static Vector3 Encode(Vector3 value)
    {
        var power = Pow(Abs(value), new Vector3(0.1593017578125f));
        var numerator = new Vector3(0.8359375f) + (power * 18.8515625f);
        var denominator = Vector3.One + (power * 18.6875f);
        return Pow(numerator / denominator, new Vector3(78.84375f));
    }
}
