// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Gpu.Examples;

internal sealed class CopyConsistency(Game game) : GpuExample(game)
{
    private const int VertexCount = 4;

    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuDataBuffer? _vertexBuffer;
    private GpuDataBuffer? _leftVertexBuffer;
    private GpuDataBuffer? _rightVertexBuffer;
    private GpuDataBuffer? _indexBuffer;
    private GpuTexture? _texture;
    private GpuTexture? _leftTexture;
    private GpuTexture? _rightTexture;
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

        ReadOnlySpan<VertexPositionTexture> leftVertices =
        [
            new(new Vector3(-1, 1, 0), new Vector2(0, 0)),
            new(new Vector3(0, 1, 0), new Vector2(1, 0)),
            new(new Vector3(0, -1, 0), new Vector2(1, 1)),
            new(new Vector3(-1, -1, 0), new Vector2(0, 1))
        ];
        ReadOnlySpan<VertexPositionTexture> rightVertices =
        [
            new(new Vector3(0, 1, 0), new Vector2(0, 0)),
            new(new Vector3(1, 1, 0), new Vector2(1, 0)),
            new(new Vector3(1, -1, 0), new Vector2(1, 1)),
            new(new Vector3(0, -1, 0), new Vector2(0, 1))
        ];
        ReadOnlySpan<ushort> indices = [0, 1, 2, 0, 2, 3];
        using var samplerOptions = new GpuSamplerOptions
        {
            AddressModeU = GpuSamplerAddressMode.ClampToEdge,
            AddressModeV = GpuSamplerAddressMode.ClampToEdge,
            AddressModeW = GpuSamplerAddressMode.ClampToEdge
        };
        return Device.TryCreateBuffer(leftVertices, GpuDataBufferUsages.Vertex, out _leftVertexBuffer) &&
               Device.TryCreateBuffer(rightVertices, GpuDataBufferUsages.Vertex, out _rightVertexBuffer) &&
               Device.TryCreateBuffer(indices, GpuDataBufferUsages.Index, out _indexBuffer) &&
               Game.TryLoadTexture("Images/ravioli.bmp", out _leftTexture) &&
               Game.TryLoadTexture("Images/ravioli_inverted.bmp", out _rightTexture) &&
               Device.CreateSampler(samplerOptions).TryGetValue(out _sampler) &&
               TryCreateCopies(_leftTexture);
    }

    public override void OnDraw()
    {
        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            commandBuffer.Submit();
            return;
        }

        Copy(commandBuffer, _leftVertexBuffer!, _leftTexture!);
        Draw(commandBuffer, swapchainTexture, GpuRenderTargetLoadOperation.Clear);

        Copy(commandBuffer, _rightVertexBuffer!, _rightTexture!);
        Draw(commandBuffer, swapchainTexture, GpuRenderTargetLoadOperation.Load);
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _pipeline?.Dispose();
        _vertexBuffer?.Dispose();
        _leftVertexBuffer?.Dispose();
        _rightVertexBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _texture?.Dispose();
        _leftTexture?.Dispose();
        _rightTexture?.Dispose();
        _sampler?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }

    private bool TryCreateCopies(GpuTexture original)
    {
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = original.Format,
            Usage = GpuTextureUsages.Sampler,
            Width = original.Width,
            Height = original.Height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return Device.CreateDataBuffer<VertexPositionTexture>(VertexCount).TryGetValue(out _vertexBuffer) &&
               Device.CreateTexture(textureOptions).TryGetValue(out _texture);
    }

    private void Copy(
        GpuCommandBuffer commandBuffer,
        GpuDataBuffer vertexBuffer,
        GpuTexture texture)
    {
        if (_vertexBuffer == null)
        {
            return;
        }

        var copyPass = commandBuffer.BeginCopyPass();
        copyPass.CopyDataBuffer(vertexBuffer, 0, _vertexBuffer, 0, Unsafe.SizeOf<VertexPositionTexture>() * VertexCount);
        copyPass.CopyTexture(
            new GpuTextureLocation { Texture = texture },
            new GpuTextureLocation { Texture = _texture! },
            texture.Width,
            texture.Height);
        copyPass.End();
    }

    private void Draw(
        GpuCommandBuffer commandBuffer,
        GpuTexture swapchainTexture,
        GpuRenderTargetLoadOperation loadOperation)
    {
        if (_pipeline == null || _vertexBuffer == null || _indexBuffer == null || _texture == null || _sampler == null)
        {
            return;
        }

        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = loadOperation,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(_pipeline);
        renderPass.BindVertexBuffer(_vertexBuffer);
        renderPass.BindIndexBuffer(_indexBuffer);
        renderPass.BindFragmentSampler(_texture, _sampler);
        renderPass.DrawPrimitivesIndexed(6, 1, 0, 0, 0);
        renderPass.End();
    }
}
