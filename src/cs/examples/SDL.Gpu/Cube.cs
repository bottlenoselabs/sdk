// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu;

internal sealed class Cube
{
    public const int IndexCount = 36;

    private GpuDataBuffer? _vertexBuffer;
    private GpuDataBuffer? _indexBuffer;

    public bool TryCreate(GpuDevice device)
    {
        ReadOnlySpan<VertexPositionColor> vertices =
        [
            new(new Vector3(-10, -10, -10), Rgba8U.Red),
            new(new Vector3(10, -10, -10), Rgba8U.Red),
            new(new Vector3(10, 10, -10), Rgba8U.Red),
            new(new Vector3(-10, 10, -10), Rgba8U.Red),

            new(new Vector3(-10, -10, 10), Rgba8U.Yellow),
            new(new Vector3(10, -10, 10), Rgba8U.Yellow),
            new(new Vector3(10, 10, 10), Rgba8U.Yellow),
            new(new Vector3(-10, 10, 10), Rgba8U.Yellow),

            new(new Vector3(-10, -10, -10), Rgba8U.Magenta),
            new(new Vector3(-10, 10, -10), Rgba8U.Magenta),
            new(new Vector3(-10, 10, 10), Rgba8U.Magenta),
            new(new Vector3(-10, -10, 10), Rgba8U.Magenta),

            new(new Vector3(10, -10, -10), Rgba8U.Lime),
            new(new Vector3(10, 10, -10), Rgba8U.Lime),
            new(new Vector3(10, 10, 10), Rgba8U.Lime),
            new(new Vector3(10, -10, 10), Rgba8U.Lime),

            new(new Vector3(-10, -10, -10), Rgba8U.Cyan),
            new(new Vector3(-10, -10, 10), Rgba8U.Cyan),
            new(new Vector3(10, -10, 10), Rgba8U.Cyan),
            new(new Vector3(10, -10, -10), Rgba8U.Cyan),

            new(new Vector3(-10, 10, -10), Rgba8U.Blue),
            new(new Vector3(-10, 10, 10), Rgba8U.Blue),
            new(new Vector3(10, 10, 10), Rgba8U.Blue),
            new(new Vector3(10, 10, -10), Rgba8U.Blue)
        ];
        ReadOnlySpan<ushort> indices =
        [
            0, 1, 2, 0, 2, 3,
            4, 5, 6, 4, 6, 7,
            8, 9, 10, 8, 10, 11,
            12, 13, 14, 12, 14, 15,
            16, 17, 18, 16, 18, 19,
            20, 21, 22, 20, 22, 23
        ];
        return device.TryCreateBuffer(vertices, GpuDataBufferUsages.Vertex, out _vertexBuffer) &&
               device.TryCreateBuffer(indices, GpuDataBufferUsages.Index, out _indexBuffer);
    }

    public void Draw(GpuRenderPass renderPass)
    {
        if (_vertexBuffer == null || _indexBuffer == null)
        {
            return;
        }

        renderPass.BindVertexBuffer(_vertexBuffer);
        renderPass.BindIndexBuffer(_indexBuffer);
        renderPass.DrawPrimitivesIndexed(IndexCount, 1, 0, 0, 0);
    }

    public void Dispose()
    {
        _vertexBuffer?.Dispose();
        _indexBuffer?.Dispose();
    }
}
