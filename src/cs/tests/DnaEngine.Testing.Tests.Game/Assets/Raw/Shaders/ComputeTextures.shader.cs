// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Reads and writes textures, together with storage buffers, which share their registers. TextureTests compares them with the CPU
#:project ../../../../../production/Assetyard/Assetyard.Shaders/Assetyard.Shaders.csproj
#:property OutputType=Library
#:include ../../../ComputeTextureUniforms.cs

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using bottlenoselabs.DnaEngine.Testing.Tests.Game;

// The unused ones are here to test that the storage buffers still have the right registers
#pragma warning disable CS9113
internal sealed class ComputeTexturesShader(
    [ComputeUniforms] ComputeTextureUniforms uniforms,
    WritableStorageBuffer<Vector4> newTints,
    StorageTexture2D pixels,
    StorageBuffer<Vector4> tints,
    Texture2D nearest,
    WritableTexture2D first,
    Texture2D linear,
    WritableTexture2D second,
    Texture2D unused,
    WritableTexture2D unusedWritable,
    StorageTexture2D unusedPixels) : Shader
#pragma warning restore CS9113
{
    [ThreadsPerGroup(ComputeTextureUniforms.ThreadsX, ComputeTextureUniforms.ThreadsY)]
    public void ComputeMain([ThreadId] UInt2 id)
    {
        // There are more threads than pixels, as groups are whole
        if (id.X >= uniforms.Size.X || id.Y >= uniforms.Size.Y)
        {
            return;
        }

        var pixelCenter = new Vector2(id.X, id.Y) + new Vector2(0.5f);
        var texCoord = pixelCenter / uniforms.Size;

        // The size is that of TexturePixels.cs
        var pixelPosition = new UInt2(id.X % 3, id.Y % 2);
        var pixel = pixels.Read(pixelPosition);
        var tint = tints[id.Y] * pixel;
        var nearestColor = nearest.SampleLevel(texCoord, 0);
        first.Write(id, Lerp(nearestColor, tint, 0.25f));
        WriteMirrored(second, id, SampleMoved(linear, texCoord));

        if (id.X == 0)
        {
            var lastRow = (uint)uniforms.Size.Y - 1;
            newTints[lastRow - id.Y] = tint;
        }
    }

    private static Vector4 SampleMoved(Texture2D texture, Vector2 texCoord)
    {
        return texture.SampleLevel(texCoord + new Vector2(0.1f, 0.3f), 0);
    }

    private void WriteMirrored(
        WritableTexture2D texture,
        UInt2 position,
        Vector4 color)
    {
        var lastColumn = (uint)uniforms.Size.X - 1;
        texture.Write(new UInt2(lastColumn - position.X, position.Y), color);
    }
}
