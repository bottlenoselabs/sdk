// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include FullscreenVaryings.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class BloomUpsampleShader([FragmentUniforms] float radius, Texture2D source) : Shader
{
    public Vector4 FragmentMain(FullscreenVaryings input)
    {
        var color = Vector3.Zero;
        for (var y = -1; y <= 1; y++)
        {
            for (var x = -1; x <= 1; x++)
            {
                var offset = new Vector2(x, y) * radius;
                var columnWeight = 2 - Abs(x);
                var rowWeight = 2 - Abs(y);
                var weight = columnWeight * rowWeight;
                color += source.Sample(input.TexCoord + offset).XYZ * weight;
            }
        }

        color /= 16;
        return new Vector4(color, 1);
    }
}
