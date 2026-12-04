// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     The six sides of a cube with one sampler, as a parameter of a shader's constructor, such as for the sky. The shader reads what it sees
///     from the cube's center in a direction. It has a slot as a <see cref="Texture2D" /> has.
/// </summary>
/// <remarks>
///     The constructor is for running a shader on the CPU, such as in a test. On the GPU, the game's sampler decides how the sides are read.
///     GPUs also mix the pixels of two sides at an edge, which this doesn't do on the CPU.
/// </remarks>
public sealed class TextureCube
{
    private const int SideCount = 6;

    private readonly ImmutableArray<Texture2D> _sides;

    /// <summary>
    ///     Initializes a new instance of the <see cref="TextureCube" /> class, to run a shader on the CPU.
    /// </summary>
    /// <param name="sides">The sides at positive X, negative X, positive Y, negative Y, positive Z and negative Z. They're squares.</param>
    /// <exception cref="ArgumentException">There aren't 6 sides, or they aren't squares of the same size.</exception>
    public TextureCube(params ReadOnlySpan<Texture2D> sides)
    {
        if (sides.Length != SideCount)
        {
            throw new ArgumentException($"A cube has {SideCount} sides, and not {sides.Length}.", nameof(sides));
        }

        foreach (var side in sides)
        {
            if (side.Size != sides[0].Size || side.Size.Width != side.Size.Height)
            {
                throw new ArgumentException("The sides of a cube are squares of the same size.", nameof(sides));
            }
        }

        _sides = [.. sides];
    }

    /// <summary>
    ///     Gets the color that's in a direction from the center. Only for the fragment stage, where the GPU chooses the mipmap: it compares the
    ///     direction with those of the pixels next to it.
    /// </summary>
    /// <param name="direction">The direction. Its length doesn't matter, but it can't be 0.</param>
    /// <returns>The color.</returns>
    [Hlsl("Sample")]
    public Vector4 Sample(Vector3 direction)
    {
        // The side is that of the longest axis. Each has its image as it looks from the center, when Z goes forward: these are GPUs' rules
        var size = Vector3.Abs(direction);
        int side;
        Vector2 position;
        float distance;
        if (size.Z >= size.X && size.Z >= size.Y)
        {
            side = direction.Z >= 0 ? 4 : 5;
            position = new Vector2(direction.Z >= 0 ? direction.X : -direction.X, -direction.Y);
            distance = size.Z;
        }
        else if (size.Y >= size.X)
        {
            side = direction.Y >= 0 ? 2 : 3;
            position = new Vector2(direction.X, direction.Y >= 0 ? direction.Z : -direction.Z);
            distance = size.Y;
        }
        else
        {
            side = direction.X >= 0 ? 0 : 1;
            position = new Vector2(direction.X >= 0 ? -direction.Z : direction.Z, -direction.Y);
            distance = size.X;
        }

        // From -1 to 1, to 0 to 1
        var texCoord = ((position / distance) + Vector2.One) / 2;
        return _sides[side].Sample(texCoord, isClamped: true);
    }

    /// <summary>
    ///     Gets the color that's in a direction from the center, in a mipmap that the shader chooses. Compute shaders can only use this one.
    /// </summary>
    /// <param name="direction">The direction. Its length doesn't matter, but it can't be 0.</param>
    /// <param name="level">The mipmap: 0 is the texture in its full size. On the CPU there's only that one.</param>
    /// <returns>The color.</returns>
    [Hlsl("SampleLevel")]
    public Vector4 SampleLevel(Vector3 direction, float level)
    {
        return Sample(direction);
    }
}
