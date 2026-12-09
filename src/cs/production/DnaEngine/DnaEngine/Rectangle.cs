// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public record struct Rectangle
{
    public int X;

    public int Y;

    public int Width;

    public int Height;

    public Rectangle(
        int x,
        int y,
        int width,
        int height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }
}
