// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public record struct RectangleF
{
    public float X;

    public float Y;

    public float Width;

    public float Height;

    public RectangleF(
        float x,
        float y,
        float width,
        float height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public readonly bool Contains(Vector2 position)
    {
        if (position.X < X)
        {
            return false;
        }

        if (position.X > X + Width)
        {
            return false;
        }

        if (position.Y < Y)
        {
            return false;
        }

        if (position.Y > Y + Height)
        {
            return false;
        }

        return true;
    }
}
