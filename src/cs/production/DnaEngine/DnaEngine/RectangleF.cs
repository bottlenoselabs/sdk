// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

/// <summary>
///     Defines a rectangle with 32-bit float components.
/// </summary>
[PublicAPI]
public record struct RectangleF
{
    /// <summary>
    ///     The X coordinate of the rectangle.
    /// </summary>
    public float X;

    /// <summary>
    ///     The Y coordinate of the rectangle.
    /// </summary>
    public float Y;

    /// <summary>
    ///     The width of the rectangle.
    /// </summary>
    public float Width;

    /// <summary>
    ///     The height of the rectangle.
    /// </summary>
    public float Height;

    /// <summary>
    ///     Initializes a new instance of the <see cref="RectangleF" /> struct.
    /// </summary>
    /// <param name="x">The X coordinate of the rectangle.</param>
    /// <param name="y">The Y coordinate of the rectangle.</param>
    /// <param name="width">The width of the rectangle.</param>
    /// <param name="height">The height of the rectangle.</param>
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

    /// <summary>
    ///     Determines whether a specified <see cref="Vector2" /> position is inside the rectangle.
    /// </summary>
    /// <param name="position">The position.</param>
    /// <returns><c>true</c> if <paramref name="position" /> is inside the rectangle; otherwise, <c>false</c>.</returns>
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
