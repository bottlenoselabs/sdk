// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/TexturedAnimatedQuad.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws the same image four times, with its own matrix and color each time. They change while it runs.
/// </summary>
internal sealed class TexturedAnimatedQuad(Game game) : GpuExample(game)
{
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuDataBuffer? _vertexBuffer;
    private GpuDataBuffer? _indexBuffer;
    private GpuTexture? _texture;
    private GpuSampler? _sampler;
    private TimeSpan _time;

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/TexturedAnimatedQuad", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/TexturedAnimatedQuad", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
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
        pipelineOptions.SetVertexAttributes<VertexPositionTexture>();
        pipelineOptions.SetVertexBufferDescription<VertexPositionTexture>();

        // See-through pixels are mixed with what's behind them
        var blendState = pipelineOptions.ColorRenderTargets[0].BlendState;
        blendState.IsEnabledBlend = true;
        blendState.SourceColorBlendFactor = GpuBlendFactor.SourceAlpha;
        blendState.DestinationColorBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.ColorBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        blendState.SourceAlphaBlendFactor = GpuBlendFactor.SourceAlpha;
        blendState.DestinationAlphaBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.AlphaBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        if (!Device.TryCreateGraphicsPipeline(pipelineOptions, out _pipeline))
        {
            return false;
        }

        ReadOnlySpan<VertexPositionTexture> vertices =
        [
            new(new Vector3(-0.5f, -0.5f, 0), new Vector2(0, 0)),
            new(new Vector3(0.5f, -0.5f, 0), new Vector2(1, 0)),
            new(new Vector3(0.5f, 0.5f, 0), new Vector2(1, 1)),
            new(new Vector3(-0.5f, 0.5f, 0), new Vector2(0, 1))
        ];
        ReadOnlySpan<ushort> indices = [0, 1, 2, 0, 2, 3];

        // Without other values, samplers are for sharp pixels
        using var samplerOptions = new GpuSamplerOptions();
        return Device.TryCreateBuffer(vertices, GpuDataBufferUsages.Vertex, out _vertexBuffer) &&
               Device.TryCreateBuffer(indices, GpuDataBufferUsages.Index, out _indexBuffer) &&
               Game.TryLoadTexture("Images/ravioli.bmp", out _texture) &&
               Device.TryCreateSampler(samplerOptions, out _sampler);
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        _time += deltaTime;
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
        renderPass.BindIndexBuffer(_indexBuffer);
        renderPass.BindFragmentSampler(_texture, _sampler);

        // One radian in a second
        var angle = (float)_time.TotalSeconds;
        var (sin, cos) = MathF.SinCos(angle);
        DrawQuad(commandBuffer, renderPass, new Vector2(-0.5f, -0.5f), angle, 0.5f + (sin * 0.5f));
        DrawQuad(commandBuffer, renderPass, new Vector2(0.5f, -0.5f), -angle, 0.5f + (cos * 0.5f));
        DrawQuad(commandBuffer, renderPass, new Vector2(-0.5f, 0.5f), angle, 0.5f + (sin * 0.2f));
        DrawQuad(commandBuffer, renderPass, new Vector2(0.5f, 0.5f), angle, 0.5f + cos);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _pipeline?.Dispose();
        _vertexBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _texture?.Dispose();
        _sampler?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }

    private static void DrawQuad(
        GpuCommandBuffer commandBuffer,
        GpuRenderPass renderPass,
        Vector2 position,
        float angle,
        float green)
    {
        // Uniforms are for the next draw calls, until they're pushed again
        var transform = Matrix4x4.CreateRotationZ(angle) * Matrix4x4.CreateTranslation(new Vector3(position, 0));
        commandBuffer.PushVertexShaderUniformData(transform);
        commandBuffer.PushFragmentShaderUniformData(new Vector4(1, green, 1, 1));
        renderPass.DrawPrimitivesIndexed(6, 1, 0, 0, 0);
    }
}
