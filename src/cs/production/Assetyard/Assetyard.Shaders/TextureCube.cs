// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

public sealed class TextureCube
{
    private const int SideCount = 6;

    private readonly ImmutableArray<Texture2D> _sides;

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

    [Hlsl("Sample")]
    public Vector4 Sample(Vector3 direction)
    {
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

        var texCoord = ((position / distance) + Vector2.One) / 2;
        return _sides[side].Sample(texCoord, isClamped: true);
    }

    [Hlsl("SampleLevel")]
    public Vector4 SampleLevel(Vector3 direction, float level)
    {
        return Sample(direction);
    }
}
