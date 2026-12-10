// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Fireworks;

internal sealed class Quads
{
    private Vertex2D[] _vertices = [];
    private int[] _indices = [];
    private int _count;

    public void Clear()
    {
        _count = 0;
    }

    public void Add(
        Vector2 topLeft,
        Vector2 size,
        Vector4 color)
    {
        Add(topLeft, size, color, color);
    }

    public void Add(
        Vector2 topLeft,
        Vector2 size,
        Vector4 topColor,
        Vector4 bottomColor)
    {
        if ((_count + 1) * 4 > _vertices.Length)
        {
            Grow();
        }

        var top = new Rgba32F(topColor);
        var bottom = new Rgba32F(bottomColor);
        var vertex = _count * 4;
        _vertices[vertex] = new Vertex2D(topLeft, top);
        _vertices[vertex + 1] = new Vertex2D(topLeft + new Vector2(size.X, 0), top);
        _vertices[vertex + 2] = new Vertex2D(topLeft + size, bottom);
        _vertices[vertex + 3] = new Vertex2D(topLeft + new Vector2(0, size.Y), bottom);
        _count++;
    }

    public void Draw(Renderer2D renderer)
    {
        if (_count > 0)
        {
            renderer.RenderGeometry(_vertices.AsSpan(0, _count * 4), _indices.AsSpan(0, _count * 6));
        }
    }

    private void Grow()
    {
        var quadCapacity = Math.Max(_vertices.Length / 4 * 2, 256);
        Array.Resize(ref _vertices, quadCapacity * 4);
        _indices = new int[quadCapacity * 6];
        for (var quad = 0; quad < quadCapacity; quad++)
        {
            var index = quad * 6;
            var vertex = quad * 4;
            _indices[index] = vertex;
            _indices[index + 1] = vertex + 1;
            _indices[index + 2] = vertex + 2;
            _indices[index + 3] = vertex + 2;
            _indices[index + 4] = vertex + 3;
            _indices[index + 5] = vertex;
        }
    }
}
