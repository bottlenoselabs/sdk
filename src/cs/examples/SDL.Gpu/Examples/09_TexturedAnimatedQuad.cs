// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Gpu.Examples;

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
        if (!Device.LoadGraphicsShader("Shaders/TexturedAnimatedQuad", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.LoadGraphicsShader("Shaders/TexturedAnimatedQuad", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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

        var blendState = pipelineOptions.ColorRenderTargets[0].BlendState;
        blendState.IsEnabledBlend = true;
        blendState.SourceColorBlendFactor = GpuBlendFactor.SourceAlpha;
        blendState.DestinationColorBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.ColorBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        blendState.SourceAlphaBlendFactor = GpuBlendFactor.SourceAlpha;
        blendState.DestinationAlphaBlendFactor = GpuBlendFactor.OneMinusSourceAlpha;
        blendState.AlphaBlendOp = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD;
        if (!Device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _pipeline))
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

        using var samplerOptions = new GpuSamplerOptions();
        return Device.TryCreateBuffer(vertices, GpuDataBufferUsages.Vertex, out _vertexBuffer) &&
               Device.TryCreateBuffer(indices, GpuDataBufferUsages.Index, out _indexBuffer) &&
               Game.TryLoadTexture("Images/ravioli.bmp", out _texture) &&
               Device.CreateSampler(samplerOptions).TryGetValue(out _sampler);
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        _time += deltaTime;
    }

    public override void OnDraw()
    {
        if (_pipeline == null || _vertexBuffer == null || _indexBuffer == null || _texture == null || _sampler == null)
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
        renderPass.BindFragmentSampler(_texture, _sampler);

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
        var transform = Matrix4x4.CreateRotationZ(angle) * Matrix4x4.CreateTranslation(new Vector3(position, 0));
        commandBuffer.PushVertexShaderUniformData(transform);
        commandBuffer.PushFragmentShaderUniformData(new Vector4(1, green, 1, 1));
        renderPass.DrawPrimitivesIndexed(6, 1, 0, 0, 0);
    }
}
