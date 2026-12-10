// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class InstancedIndexed(Game game) : GpuExample(game)
{
    private const int InstanceCount = 16;

    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuDataBuffer? _vertexBuffer;
    private GpuDataBuffer? _indexBuffer;
    private bool _hasVertexOffset;
    private bool _hasIndexOffset;
    private bool _hasIndices = true;

    public override string Status => "Left for a vertex offset, Right for an index offset, Up for no indices";

    public override bool TryStart()
    {
        if (!Device.LoadGraphicsShader("Shaders/InstancedIndexed", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.LoadGraphicsShader("Shaders/InstancedIndexed", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
        {
            return false;
        }

        using var pipelineOptions = new GpuGraphicsPipelineOptions
        {
            VertexShader = _vertexShader,
            FragmentShader = _fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        pipelineOptions.SetRenderTargetColor(Window.Swapchain!);
        pipelineOptions.SetVertexAttributes<VertexPositionColor>();
        pipelineOptions.SetVertexBufferDescription<VertexPositionColor>();
        if (!Device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _pipeline))
        {
            return false;
        }

        ReadOnlySpan<VertexPositionColor> vertices =
        [
            new(new Vector3(-1, -1, 0), Rgba8U.Red),
            new(new Vector3(1, -1, 0), Rgba8U.Lime),
            new(new Vector3(0, 1, 0), Rgba8U.Blue),
            new(new Vector3(-1, -1, 0), Rgba8U.Orange),
            new(new Vector3(1, -1, 0), Rgba8U.Green),
            new(new Vector3(0, 1, 0), Rgba8U.Cyan),
            new(new Vector3(-1, -1, 0), Rgba8U.White),
            new(new Vector3(1, -1, 0), Rgba8U.White),
            new(new Vector3(0, 1, 0), Rgba8U.White)
        ];

        ReadOnlySpan<ushort> indices = [0, 1, 2, 3, 4, 5];
        return Device.TryCreateBuffer(vertices, GpuDataBufferUsages.Vertex, out _vertexBuffer) &&
               Device.TryCreateBuffer(indices, GpuDataBufferUsages.Index, out _indexBuffer);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Left)
        {
            _hasVertexOffset = !_hasVertexOffset;
        }
        else if (e.Key == KeyboardKey.Right)
        {
            _hasIndexOffset = !_hasIndexOffset;
        }
        else if (e.Key == KeyboardKey.Up)
        {
            _hasIndices = !_hasIndices;
        }
    }

    public override void OnDraw()
    {
        if (_indexBuffer == null || _pipeline == null || _vertexBuffer == null)
        {
            return;
        }

        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            commandBuffer.Submit();
            return;
        }

        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(_pipeline);
        renderPass.BindVertexBuffer(_vertexBuffer);

        var vertexOffset = _hasVertexOffset ? 3 : 0;
        if (_hasIndices)
        {
            var firstIndex = _hasIndexOffset ? 3 : 0;
            renderPass.BindIndexBuffer(_indexBuffer, indexElementSize: sizeof(ushort));
            renderPass.DrawPrimitivesIndexed(3, InstanceCount, firstIndex, vertexOffset, 0);
        }
        else
        {
            renderPass.DrawPrimitives(3, InstanceCount, vertexOffset, 0);
        }

        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _pipeline?.Dispose();
        _vertexBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }
}
