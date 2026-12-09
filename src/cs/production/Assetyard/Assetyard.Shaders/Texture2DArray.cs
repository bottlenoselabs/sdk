// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

public sealed class Texture2DArray
{
    private readonly ImmutableArray<Texture2D> _layers;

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

    [Hlsl("Sample")]
    public Vector4 Sample(Vector2 texCoord, uint layer)
    {
        return _layers[(int)Math.Min(layer, (uint)_layers.Length - 1)].Sample(texCoord);
    }

    [Hlsl("SampleLevel")]
    public Vector4 SampleLevel(
        Vector2 texCoord,
        uint layer,
        float level)
    {
        return Sample(texCoord, layer);
    }
}
