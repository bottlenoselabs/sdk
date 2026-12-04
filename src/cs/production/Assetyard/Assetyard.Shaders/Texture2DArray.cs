// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     Several textures of the same size with one sampler, as a parameter of a shader's constructor. The shader chooses which one it reads.
///     It has a slot as a <see cref="Texture2D" /> has.
/// </summary>
/// <remarks>
///     The constructor is for running a shader on the CPU, such as in a test. On the GPU, the game's sampler decides how the textures are
///     read.
/// </remarks>
public sealed class Texture2DArray
{
    private readonly ImmutableArray<Texture2D> _layers;

    /// <summary>
    ///     Initializes a new instance of the <see cref="Texture2DArray" /> class, to run a shader on the CPU.
    /// </summary>
    /// <param name="layers">The textures. What they say about sampling is used too.</param>
    /// <exception cref="ArgumentException">There are no textures, or they have different sizes.</exception>
    public Texture2DArray(params ReadOnlySpan<Texture2D> layers)
    {
        if (layers.IsEmpty)
        {
            throw new ArgumentException("A texture array has at least one layer.", nameof(layers));
        }

        foreach (var layer in layers)
        {
            if (layer.Size != layers[0].Size)
            {
                throw new ArgumentException("The layers of a texture array have the same size.", nameof(layers));
            }
        }

        _layers = [.. layers];
    }

    /// <summary>
    ///     Gets the color at a position, from 0, 0 at the top left to 1, 1 at the bottom right. Only for the fragment stage, where the GPU
    ///     chooses the mipmap: it compares the position with those of the pixels next to it.
    /// </summary>
    /// <param name="texCoord">The position.</param>
    /// <param name="layer">Which texture, from 0. After the last one, it's the last one.</param>
    /// <returns>The color.</returns>
    [Hlsl("Sample")]
    public Vector4 Sample(Vector2 texCoord, uint layer)
    {
        return _layers[(int)Math.Min(layer, (uint)_layers.Length - 1)].Sample(texCoord);
    }

    /// <summary>
    ///     Gets the color at a position, from 0, 0 at the top left to 1, 1 at the bottom right, in a mipmap that the shader chooses. Compute
    ///     shaders can only use this one.
    /// </summary>
    /// <param name="texCoord">The position.</param>
    /// <param name="layer">Which texture, from 0. After the last one, it's the last one.</param>
    /// <param name="level">The mipmap: 0 is the texture in its full size. On the CPU there's only that one.</param>
    /// <returns>The color.</returns>
    [Hlsl("SampleLevel")]
    public Vector4 SampleLevel(
        Vector2 texCoord,
        uint layer,
        float level)
    {
        return Sample(texCoord, layer);
    }
}
