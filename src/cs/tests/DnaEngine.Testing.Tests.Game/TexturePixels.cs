// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     The pixels of the textures that Textures.shader.cs is given.
/// </summary>
internal static class TexturePixels
{
    public const int Width = 3;
    public const int Height = 2;

    /// <summary>
    ///     Gets the bytes of a texture: red, green, blue and alpha of each pixel. Each slot has other colors.
    /// </summary>
    public static byte[] GetBytes(int slot)
    {
        var bytes = new byte[Width * Height * 4];
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)((i * 67) + (slot * 41));
        }

        return bytes;
    }

    /// <summary>
    ///     Gets the colors that a shader reads from it.
    /// </summary>
    public static Vector4[] GetColors(int slot)
    {
        return GetBytes(slot).Chunk(4).Select(pixel => new Vector4(pixel[0], pixel[1], pixel[2], pixel[3]) / 255).ToArray();
    }
}
