// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

public sealed class WritableTexture2D(int width, int height)
{
    private readonly int _width = width;
    private readonly int _height = height;
    private readonly Vector4[] _pixels = new Vector4[width * height];

    public void Write(UInt2 position, Vector4 color)
    {
        _pixels[GetIndex(position)] = color;
    }

    public Vector4 GetPixel(UInt2 position)
    {
        return _pixels[GetIndex(position)];
    }

    private int GetIndex(UInt2 position)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position.X, (uint)_width, nameof(position));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position.Y, (uint)_height, nameof(position));
        return (int)((position.Y * _width) + position.X);
    }
}
