// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/InstancedIndexed.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws 16 triangles with one draw call: the shader puts each instance somewhere else. Keys change which vertices are drawn.
/// </summary>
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
        if (!Device.TryLoadGraphicsShader("Shaders/InstancedIndexed", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/InstancedIndexed", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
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
        if (!Device.TryCreateGraphicsPipeline(pipelineOptions, out _pipeline))
        {
            return false;
        }

        // The same triangle three times, with other colors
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

        // Only for the first two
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
        var commandBuffer = Device.GetCommandBuffer();
        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            // The window is minimized, for example: nothing to draw into this frame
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
            // The vertex offset is added to each index: with both, it's the third triangle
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
