// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Gpu.Examples;

internal sealed class ComputeSpriteBatch(Game game) : GpuExample(game)
{
    private const int ThreadsPerGroup = 64;

    private readonly Sprites _sprites = new();
    private GpuComputeShader? _computeShader;
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuDataBuffer? _vertexBuffer;
    private GpuDataBuffer? _indexBuffer;
    private GpuTexture? _texture;
    private GpuSampler? _sampler;

    public override bool TryStart()
    {
        if (!Device.LoadGraphicsShader("Shaders/TexturedQuadColor", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.LoadGraphicsShader("Shaders/TexturedQuadColor", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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
        pipelineOptions.SetVertexAttributes<VertexPositionTextureColor>();
        pipelineOptions.SetVertexBufferDescription<VertexPositionTextureColor>();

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

        var indices = new int[Sprites.Count * 6];
        for (var sprite = 0; sprite < Sprites.Count; sprite++)
        {
            var vertex = sprite * 4;
            ReadOnlySpan<int> spriteIndices = [vertex, vertex + 1, vertex + 2, vertex + 3, vertex + 2, vertex + 1];
            spriteIndices.CopyTo(indices.AsSpan(sprite * 6));
        }

        const GpuDataBufferUsages vertexUsages = GpuDataBufferUsages.ComputeStorageWrite | GpuDataBufferUsages.Vertex;
        using var samplerOptions = new GpuSamplerOptions
        {
            AddressModeU = GpuSamplerAddressMode.ClampToEdge,
            AddressModeV = GpuSamplerAddressMode.ClampToEdge
        };
        return Device.LoadComputeShader("Shaders/ComputeSpriteBatch").TryGetValue(out _computeShader) &&
               Device.CreateDataBuffer<VertexPositionTextureColor>(Sprites.Count * 4, usages: vertexUsages).TryGetValue(out _vertexBuffer) &&
               Device.TryCreateBuffer<int>(indices, GpuDataBufferUsages.Index, out _indexBuffer) &&
               Game.TryLoadTexture("Images/ravioli_atlas.bmp", out _texture) &&
               Device.CreateSampler(samplerOptions).TryGetValue(out _sampler) &&
               _sprites.TryCreate(Device, Window.Swapchain!, GpuDataBufferUsages.ComputeStorageRead);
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

        _sprites.Update(commandBuffer, Window.SizeInPixels);

        var computePass = commandBuffer.BeginComputePass(new GpuComputePassParameters
        {
            DataBufferWriteBindings = [new() { Buffer = _vertexBuffer!, IsCycled = true }]
        });
        computePass.BindShader(_computeShader!);
        computePass.BindStorageBuffer(_sprites.Buffer!);
        computePass.Dispatch(Sprites.Count / ThreadsPerGroup, 1, 1);
        computePass.End();

        var camera = Matrix4x4.CreateOrthographicOffCenter(0, Window.SizeInPixels.Width, Window.SizeInPixels.Height, 0, 0, -1);
        commandBuffer.PushVertexShaderUniformData(camera);

        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(_pipeline);
        renderPass.BindVertexBuffer(_vertexBuffer);
        renderPass.BindIndexBuffer(_indexBuffer, indexElementSize: sizeof(int));
        renderPass.BindFragmentSampler(_texture, _sampler);
        renderPass.DrawPrimitivesIndexed(Sprites.Count * 6, 1, 0, 0, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _sprites.Dispose();
        _pipeline?.Dispose();
        _vertexBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _texture?.Dispose();
        _sampler?.Dispose();
        _computeShader?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }
}
