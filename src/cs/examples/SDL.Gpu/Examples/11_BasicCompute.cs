// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class BasicCompute(Game game) : GpuExample(game)
{
    private const int TextureWidth = 640;
    private const int TextureHeight = 480;

    private const int ThreadsPerGroup = 8;

    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuDataBuffer? _vertexBuffer;
    private GpuTexture? _texture;
    private GpuSampler? _sampler;

    public override bool TryStart()
    {
        if (!Device.LoadGraphicsShader("Shaders/TexturedQuad", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.LoadGraphicsShader("Shaders/TexturedQuad", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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
        if (!Device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _pipeline))
        {
            return false;
        }

        ReadOnlySpan<VertexPositionTexture> vertices =
        [
            new(new Vector3(-1, -1, 0), new Vector2(0, 1)),
            new(new Vector3(1, -1, 0), new Vector2(1, 1)),
            new(new Vector3(1, 1, 0), new Vector2(1, 0)),
            new(new Vector3(-1, -1, 0), new Vector2(0, 1)),
            new(new Vector3(1, 1, 0), new Vector2(1, 0)),
            new(new Vector3(-1, 1, 0), new Vector2(0, 0))
        ];

        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = GpuTextureFormat.R8G8B8A8_UNORM,
            Usage = GpuTextureUsages.ComputeStorageWrite | GpuTextureUsages.Sampler,
            Width = TextureWidth,
            Height = TextureHeight,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        using var samplerOptions = new GpuSamplerOptions();
        return Device.TryCreateBuffer(vertices, GpuDataBufferUsages.Vertex, out _vertexBuffer) &&
               Device.CreateTexture(textureOptions).TryGetValue(out _texture) &&
               Device.CreateSampler(samplerOptions).TryGetValue(out _sampler) &&
               TryFillTexture(_texture);
    }

    public override void OnDraw()
    {
        if (_pipeline == null || _vertexBuffer == null || _texture == null || _sampler == null)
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
        renderPass.BindFragmentSampler(_texture, _sampler);
        renderPass.DrawPrimitives(6, 1, 0, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _pipeline?.Dispose();
        _vertexBuffer?.Dispose();
        _texture?.Dispose();
        _sampler?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }

    private bool TryFillTexture(GpuTexture texture)
    {
        if (!Device.LoadComputeShader("Shaders/BasicCompute").TryGetValue(out var computeShader))
        {
            return false;
        }

        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return false;
        }

        var computePass = commandBuffer.BeginComputePass(new GpuComputePassParameters
        {
            TextureWriteBindings = [new() { Texture = texture }]
        });
        computePass.BindShader(computeShader);
        computePass.Dispatch(TextureWidth / ThreadsPerGroup, TextureHeight / ThreadsPerGroup, 1);
        computePass.End();
        commandBuffer.Submit();

        computeShader.Dispose();
        return true;
    }
}
