// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/Blit2DArray.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Copies the two images of a texture to another one with half the size, and draws both textures: the copy is on the right.
/// </summary>
internal sealed class Blit2DArray(Game game) : GpuExample(game)
{
    private const int LayerCount = 2;

    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuDataBuffer? _vertexBuffer;
    private GpuDataBuffer? _indexBuffer;
    private GpuTexture? _sourceTexture;
    private GpuTexture? _destinationTexture;
    private GpuSampler? _sampler;

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/TexturedQuadArray", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/TexturedQuadArray", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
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
        if (!Device.TryCreateGraphicsPipeline(pipelineOptions, out _pipeline))
        {
            return false;
        }

        ReadOnlySpan<VertexPositionTexture> vertices =
        [
            // The left half of the window
            new(new Vector3(-1, 1, 0), new Vector2(0, 0)),
            new(new Vector3(0, 1, 0), new Vector2(1, 0)),
            new(new Vector3(0, -1, 0), new Vector2(1, 1)),
            new(new Vector3(-1, -1, 0), new Vector2(0, 1)),

            // The right half
            new(new Vector3(0, 1, 0), new Vector2(0, 0)),
            new(new Vector3(1, 1, 0), new Vector2(1, 0)),
            new(new Vector3(1, -1, 0), new Vector2(1, 1)),
            new(new Vector3(0, -1, 0), new Vector2(0, 1))
        ];
        ReadOnlySpan<ushort> indices = [0, 1, 2, 0, 2, 3];
        ReadOnlySpan<string> images = ["Images/ravioli.bmp", "Images/ravioli_inverted.bmp"];
        using var samplerOptions = new GpuSamplerOptions
        {
            AddressModeU = GpuSamplerAddressMode.ClampToEdge,
            AddressModeV = GpuSamplerAddressMode.ClampToEdge,
            AddressModeW = GpuSamplerAddressMode.ClampToEdge
        };
        return Device.TryCreateBuffer(vertices, GpuDataBufferUsages.Vertex, out _vertexBuffer) &&
               Device.TryCreateBuffer(indices, GpuDataBufferUsages.Index, out _indexBuffer) &&
               Game.TryLoadTexture(GpuTextureType.TwoDimensionalArray, images, out _sourceTexture) &&
               Device.TryCreateSampler(samplerOptions, out _sampler) &&
               TryCopy(_sourceTexture);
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
        renderPass.BindFragmentSampler(_sourceTexture, _sampler);
        renderPass.DrawPrimitivesIndexed(6, 1, 0, 0, 0);
        renderPass.BindFragmentSampler(_destinationTexture, _sampler);
        renderPass.DrawPrimitivesIndexed(6, 1, 0, 4, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _pipeline?.Dispose();
        _vertexBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _sourceTexture?.Dispose();
        _destinationTexture?.Dispose();
        _sampler?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }

    private bool TryCopy(GpuTexture source)
    {
        // Copying with another size draws, so it's a render target
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensionalArray,
            Format = source.Format,
            Usage = GpuTextureUsages.Sampler | GpuTextureUsages.ColorRenderTarget,
            Width = source.Width / 2,
            Height = source.Height / 2,
            LayersCountOrDepth = LayerCount,
            MipmapLevelsCount = 1
        };
        if (!Device.TryCreateTexture(textureOptions, out _destinationTexture))
        {
            return false;
        }

        var commandBuffer = Device.GetCommandBuffer();
        for (var layer = 0; layer < LayerCount; layer++)
        {
            commandBuffer.BlitTexture(new GpuBlitInfo
            {
                Source = new GpuBlitInfoTextureRegion
                {
                    Texture = source,
                    LayerOrDepthPlane = layer,
                    Bounds = new Rectangle { Width = source.Width, Height = source.Height }
                },
                Destination = new GpuBlitInfoTextureRegion
                {
                    Texture = _destinationTexture,
                    LayerOrDepthPlane = layer,
                    Bounds = new Rectangle { Width = _destinationTexture.Width, Height = _destinationTexture.Height }
                },
                LoadOperation = GpuRenderTargetLoadOperation.DontCare,
                FilterMode = GpuSamplerFilterMode.Linear
            });
        }

        commandBuffer.Submit();
        return true;
    }
}
