// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/TexturedQuad.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Draws an image on two triangles, with each kind of sampler.
/// </summary>
internal sealed class TexturedQuad(Game game) : GpuExample(game)
{
    private readonly Samplers _samplers = new();
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuDataBuffer? _vertexBuffer;
    private GpuDataBuffer? _indexBuffer;
    private GpuTexture? _texture;

    public override string Status => _samplers.Status;

    public override bool TryStart()
    {
        if (!Device.TryLoadGraphicsShader("Shaders/TexturedQuad", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryLoadGraphicsShader("Shaders/TexturedQuad", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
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

        // Further than the texture goes, to see what the samplers do there
        ReadOnlySpan<VertexPositionTexture> vertices =
        [
            new(new Vector3(-1, 1, 0), new Vector2(0, 0)),
            new(new Vector3(1, 1, 0), new Vector2(4, 0)),
            new(new Vector3(1, -1, 0), new Vector2(4, 4)),
            new(new Vector3(-1, -1, 0), new Vector2(0, 4))
        ];
        ReadOnlySpan<ushort> indices = [0, 1, 2, 0, 2, 3];
        return Device.TryCreateBuffer(vertices, GpuDataBufferUsages.Vertex, out _vertexBuffer) &&
               Device.TryCreateBuffer(indices, GpuDataBufferUsages.Index, out _indexBuffer) &&
               Game.TryLoadTexture("Images/ravioli.bmp", out _texture) &&
               _samplers.TryCreate(Device);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        _samplers.OnKeyDown(e.Key);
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
        renderPass.BindFragmentSampler(_texture, _samplers.Current);
        renderPass.DrawPrimitivesIndexed(6, 1, 0, 0, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _samplers.Dispose();
        _pipeline?.Dispose();
        _vertexBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _texture?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }
}
