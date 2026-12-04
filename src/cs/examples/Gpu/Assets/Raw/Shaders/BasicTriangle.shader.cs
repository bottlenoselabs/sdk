// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// A triangle with a color at each corner
// Changed from a shader of SDL_gpu_examples: see README.md
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;

internal sealed class BasicTriangleShader : Shader
{
    // There are no vertices in a buffer, only their numbers: 0, 1 and 2
    public Varyings VertexMain([VertexId] uint id)
    {
        // The window goes from (-1, -1) at its bottom left to (1, 1) at its top right
        var bottomLeft = new Vector2(-1, -1);
        var bottomRight = new Vector2(1, -1);
        var top = new Vector2(0, 1);

        var position = top;
        var color = new Vector3(0, 0, 1);
        if (id == 0)
        {
            position = bottomLeft;
            color = new Vector3(1, 0, 0);
        }
        else if (id == 1)
        {
            position = bottomRight;
            color = new Vector3(0, 1, 0);
        }

        Varyings output;
        output.Color = new Vector4(color, 1);
        output.Position = new Vector4(position, 0, 1);
        return output;
    }

    // The GPU mixes the colors of the corners for the pixels between them
    public Vector4 FragmentMain(Varyings input)
    {
        return input.Color;
    }

    internal struct Varyings
    {
        public Vector4 Color;

        [Position]
        public Vector4 Position;
    }
}
