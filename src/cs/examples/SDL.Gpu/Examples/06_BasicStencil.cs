// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/BasicStencil.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws a triangle with a hole, where a smaller one was drawn before, with the stencil values of a depth-stencil texture.
/// </summary>
internal sealed class BasicStencil(Game game) : GpuExample(game)
{
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _maskPipeline;
    private GpuGraphicsPipeline? _maskedPipeline;
    private GpuDataBuffer? _vertexBuffer;
    private GpuTexture? _depthStencilTexture;

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/PositionColor", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/PositionColor", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
        {
            return false;
        }

        // Not every GPU has the same ones
        var depthStencilFormat = Device.SupportedDepthStencilTargetFormat;
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = depthStencilFormat,
            Usage = GpuTextureUsages.DepthStencilRenderTarget,
            Width = Window.SizeInPixels.Width,
            Height = Window.SizeInPixels.Height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        if (!Device.TryCreateTexture(textureOptions, out _depthStencilTexture))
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
        pipelineOptions.IsEnabledDepthStencilRenderTarget = true;
        pipelineOptions.DepthStencilRenderTargetFormat = depthStencilFormat;

        // The mask: no pixel passes the test, so none has a color, but each of them writes the stencil reference
        var depthStencilState = pipelineOptions.DepthStencilState;
        depthStencilState.IsEnabledStencilTest = true;
        depthStencilState.WriteMask = 0xFF;
        SetStencilOperations(depthStencilState.FrontStencilState, GpuCompareOp.Never, GpuStencilOp.Replace);
        SetStencilOperations(depthStencilState.BackStencilState, GpuCompareOp.Never, GpuStencilOp.Replace);
        if (!Device.TryCreateGraphicsPipeline(pipelineOptions, out _maskPipeline))
        {
            return false;
        }

        // What's masked: only pixels pass whose stencil value is the reference, and they don't change it
        depthStencilState.ReadMask = 0xFF;
        depthStencilState.WriteMask = 0;
        SetStencilOperations(depthStencilState.FrontStencilState, GpuCompareOp.Equal, GpuStencilOp.Keep);
        SetStencilOperations(depthStencilState.BackStencilState, GpuCompareOp.Never, GpuStencilOp.Keep);
        if (!Device.TryCreateGraphicsPipeline(pipelineOptions, out _maskedPipeline))
        {
            return false;
        }

        ReadOnlySpan<VertexPositionColor> vertices =
        [
            // The mask, whose color isn't shown
            new(new Vector3(-0.5f, -0.5f, 0), Rgba8U.Yellow),
            new(new Vector3(0.5f, -0.5f, 0), Rgba8U.Yellow),
            new(new Vector3(0, 0.5f, 0), Rgba8U.Yellow),

            // What's masked
            new(new Vector3(-1, -1, 0), Rgba8U.Red),
            new(new Vector3(1, -1, 0), Rgba8U.Lime),
            new(new Vector3(0, 1, 0), Rgba8U.Blue)
        ];
        return Device.TryCreateBuffer(vertices, GpuDataBufferUsages.Vertex, out _vertexBuffer);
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

        var depthStencilTarget = new GpuRenderTargetInfoDepthStencil
        {
            Texture = _depthStencilTexture,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.DontCare,
            ClearStencil = 0,
            StencilLoadOperation = GpuRenderTargetLoadOperation.Clear,
            StencilStoreOp = GpuRenderTargetStoreOp.DontCare,
            IsTextureCycled = true
        };
        var renderPass = commandBuffer.BeginRenderPass(depthStencilTarget, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindVertexBuffer(_vertexBuffer);

        renderPass.BindPipeline(_maskPipeline);
        renderPass.SetStencilReference(1);
        renderPass.DrawPrimitives(3, 1, 0, 0);

        // The texture was cleared to 0, so that's the value outside of the mask. With 1, only what's inside of it would be drawn
        renderPass.BindPipeline(_maskedPipeline);
        renderPass.SetStencilReference(0);
        renderPass.DrawPrimitives(3, 1, 3, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _maskPipeline?.Dispose();
        _maskedPipeline?.Dispose();
        _vertexBuffer?.Dispose();
        _depthStencilTexture?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }

    private static void SetStencilOperations(
        GpuGraphicsPipelineStencilOpState state,
        GpuCompareOp compareOperation,
        GpuStencilOp failOperation)
    {
        state.CompareOp = compareOperation;
        state.FailOp = failOperation;
        state.PassOp = GpuStencilOp.Keep;
        state.DepthFailOp = GpuStencilOp.Keep;
    }
}
