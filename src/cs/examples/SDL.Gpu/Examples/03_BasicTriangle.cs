// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/BasicTriangle.c of SDL_gpu_examples: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws a triangle without any vertices: the shader makes them. Keys show only its lines, or a part of it.
/// </summary>
internal sealed class BasicTriangle(Game game) : GpuExample(game)
{
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _fillPipeline;
    private GpuGraphicsPipeline? _linePipeline;
    private bool _hasLines;
    private bool _hasSmallViewport;
    private bool _hasScissorRectangle;

    public override string Status => "Left for lines, Down for a small viewport, Right for a scissor rectangle";

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/BasicTriangle", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/BasicTriangle", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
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
        if (!Device.TryCreateGraphicsPipeline(pipelineOptions, out _fillPipeline))
        {
            return false;
        }

        // What is drawn is part of a pipeline, so lines need another one
        pipelineOptions.RasterizerState.FillMode = GpuGraphicsPipelineFillMode.Line;
        return Device.TryCreateGraphicsPipeline(pipelineOptions, out _linePipeline);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Left)
        {
            _hasLines = !_hasLines;
        }
        else if (e.Key == KeyboardKey.Down)
        {
            _hasSmallViewport = !_hasSmallViewport;
        }
        else if (e.Key == KeyboardKey.Right)
        {
            _hasScissorRectangle = !_hasScissorRectangle;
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
        renderPass.BindPipeline(_hasLines ? _linePipeline : _fillPipeline);

        var (halfWidth, halfHeight) = (swapchainTexture.Width / 2, swapchainTexture.Height / 2);
        if (_hasSmallViewport)
        {
            // Everything is drawn smaller, in the middle of the window
            renderPass.SetViewport(new GpuViewport
            {
                X = halfWidth / 2f,
                Y = halfHeight / 2f,
                Width = halfWidth,
                Height = halfHeight,
                MinDepth = 0,
                MaxDepth = 1
            });
        }

        if (_hasScissorRectangle)
        {
            // Only pixels in the window's bottom right are drawn
            renderPass.SetScissorRectangle(new Rectangle { X = halfWidth, Y = halfHeight, Width = halfWidth, Height = halfHeight });
        }

        renderPass.DrawPrimitives(3, 1, 0, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _fillPipeline?.Dispose();
        _linePipeline?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }
}
