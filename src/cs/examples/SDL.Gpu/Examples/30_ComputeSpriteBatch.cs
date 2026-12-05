// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/ComputeSpriteBatch.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws many sprites with one draw call: a compute shader makes their vertices. PullSpriteBatch is faster, and this is to show how a
///     compute shader gives something to a render pass.
/// </summary>
internal sealed class ComputeSpriteBatch(Game game) : GpuExample(game)
{
    // Of the shader. The number of sprites is a multiple of it, so there's a thread for each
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
        if (!Device.TryLoadGraphicsShader("Shaders/TexturedQuadColor", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/TexturedQuadColor", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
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

        // Two triangles for each sprite, from its four vertices: top left, top right, bottom left, bottom right
        var indices = new int[Sprites.Count * 6];
        for (var sprite = 0; sprite < Sprites.Count; sprite++)
        {
            var vertex = sprite * 4;
            ReadOnlySpan<int> spriteIndices = [vertex, vertex + 1, vertex + 2, vertex + 3, vertex + 2, vertex + 1];
            spriteIndices.CopyTo(indices.AsSpan(sprite * 6));
        }

        // The compute shader writes the vertices, and the vertex shader reads them
        const GpuDataBufferUsages vertexUsages = GpuDataBufferUsages.ComputeStorageWrite | GpuDataBufferUsages.Vertex;
        using var samplerOptions = new GpuSamplerOptions
        {
            AddressModeU = GpuSamplerAddressMode.ClampToEdge,
            AddressModeV = GpuSamplerAddressMode.ClampToEdge
        };
        return Device.TryLoadComputeShader("Shaders/ComputeSpriteBatch", out _computeShader) &&
               Device.TryCreateDataBuffer<VertexPositionTextureColor>(Sprites.Count * 4, out _vertexBuffer, usages: vertexUsages) &&
               Device.TryCreateBuffer<int>(indices, GpuDataBufferUsages.Index, out _indexBuffer) &&
               Game.TryLoadTexture("Images/ravioli_atlas.bmp", out _texture) &&
               Device.TryCreateSampler(samplerOptions, out _sampler) &&
               _sprites.TryCreate(Device, Window.Swapchain!, GpuDataBufferUsages.ComputeStorageRead);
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

        _sprites.Update(commandBuffer, Window.SizeInPixels);

        var computePass = commandBuffer.BeginComputePass(new GpuComputePassParameters
        {
            DataBufferWriteBindings = [new() { Buffer = _vertexBuffer!, IsCycled = true }]
        });
        computePass.BindShader(_computeShader!);
        computePass.BindStorageBuffer(_sprites.Buffer!);
        computePass.Dispatch(Sprites.Count / ThreadsPerGroup, 1, 1);
        computePass.End();

        // From pixels, with (0, 0) at the window's top left, to what the GPU has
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
