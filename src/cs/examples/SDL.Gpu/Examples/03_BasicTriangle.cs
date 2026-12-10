// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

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
        if (!Device.LoadGraphicsShader("Shaders/BasicTriangle", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.LoadGraphicsShader("Shaders/BasicTriangle", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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
        if (!Device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _fillPipeline))
        {
            return false;
        }

        pipelineOptions.RasterizerState.FillMode = GpuGraphicsPipelineFillMode.Line;
        return Device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _linePipeline);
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
        if (_fillPipeline == null || _linePipeline == null)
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
        renderPass.BindPipeline(_hasLines ? _linePipeline : _fillPipeline);

        var (halfWidth, halfHeight) = (swapchainTexture.Width / 2, swapchainTexture.Height / 2);
        if (_hasSmallViewport)
        {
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
