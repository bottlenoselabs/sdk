// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class DrawIndirect(Game game) : GpuExample(game)
{
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuDataBuffer? _vertexBuffer;
    private GpuDataBuffer? _indexBuffer;
    private GpuDataBuffer? _drawBuffer;

    public override bool TryStart()
    {
        if (!Device.LoadGraphicsShader("Shaders/PositionColor", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.LoadGraphicsShader("Shaders/PositionColor", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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
            new(new Vector3(1, 1, 0), Rgba8U.Blue),
            new(new Vector3(-1, 1, 0), Rgba8U.White),

            new(new Vector3(1, -1, 0), Rgba8U.Lime),
            new(new Vector3(0, -1, 0), Rgba8U.Blue),
            new(new Vector3(0.5f, 1, 0), Rgba8U.Red),

            new(new Vector3(-1, -1, 0), Rgba8U.Lime),
            new(new Vector3(0, -1, 0), Rgba8U.Blue),
            new(new Vector3(-0.5f, 1, 0), Rgba8U.Red)
        ];
        ReadOnlySpan<ushort> indices = [0, 1, 2, 0, 2, 3];
        ReadOnlySpan<DrawCommands> drawCommands =
        [
            new()
            {
                Square = new GpuIndexedIndirectDrawCommand { IndexCount = 6, InstanceCount = 1 },
                RightTriangle = new GpuIndirectDrawCommand { VertexCount = 3, InstanceCount = 1, FirstVertexIndex = 4 },
                LeftTriangle = new GpuIndirectDrawCommand { VertexCount = 3, InstanceCount = 1, FirstVertexIndex = 7 }
            }
        ];
        return Device.TryCreateBuffer(vertices, GpuDataBufferUsages.Vertex, out _vertexBuffer) &&
               Device.TryCreateBuffer(indices, GpuDataBufferUsages.Index, out _indexBuffer) &&
               Device.TryCreateBuffer(drawCommands, GpuDataBufferUsages.Indirect, out _drawBuffer);
    }

    public override void OnDraw()
    {
        if (_pipeline == null || _vertexBuffer == null || _indexBuffer == null || _drawBuffer == null)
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
        renderPass.BindIndexBuffer(_indexBuffer);

        var trianglesOffset = Unsafe.SizeOf<GpuIndexedIndirectDrawCommand>();
        renderPass.DrawPrimitivesIndexedIndirect(_drawBuffer);
        renderPass.DrawPrimitivesIndirect(_drawBuffer, trianglesOffset, 2);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _pipeline?.Dispose();
        _vertexBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _drawBuffer?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }

    private struct DrawCommands
    {
        public GpuIndexedIndirectDrawCommand Square;
        public GpuIndirectDrawCommand RightTriangle;
        public GpuIndirectDrawCommand LeftTriangle;
    }
}
