// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Shows two textures with depth as gray: the first one in the top half, and the second one in the bottom half
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include FullscreenVaryings.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class DepthArrayShader(Texture2DArray depths) : Shader
{
    public FullscreenVaryings VertexMain([VertexId] uint id)
    {
        return FullscreenVaryings.GetCorner(id);
    }

    public Vector4 FragmentMain(FullscreenVaryings input)
    {
        var layer = input.TexCoord.Y > 0.5f ? 1u : 0u;
        var depth = depths.Sample(input.TexCoord, layer).X;
        return new Vector4(new Vector3(depth), 1);
    }
}
