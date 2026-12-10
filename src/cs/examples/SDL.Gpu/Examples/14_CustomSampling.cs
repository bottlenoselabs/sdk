// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class CustomSampling(Game game) : GpuExample(game)
{
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GpuTexture? _texture;
    private bool _isMixed;

    public override string Status => $"{(_isMixed ? "each pixel mixed with four others" : "each pixel as it is")} (Left and Right)";

    public override bool TryStart()
    {
        if (!Device.LoadGraphicsShader("Shaders/CustomSampling", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.LoadGraphicsShader("Shaders/CustomSampling", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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
        return Device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _pipeline) &&
               Game.TryLoadTexture("Images/ravioli.bmp", out _texture, usages: GpuTextureUsages.GraphicsStorageRead);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key is KeyboardKey.Left or KeyboardKey.Right)
        {
            _isMixed = !_isMixed;
        }
    }

    public override void OnDraw()
    {
        if (_pipeline == null)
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

        commandBuffer.PushFragmentShaderUniformData(new Vector2(_texture!.Width, _texture.Height));
        commandBuffer.PushFragmentShaderUniformData(_isMixed ? 1u : 0u, 1);
        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(_pipeline);
        renderPass.BindFragmentStorageTexture(_texture);

        renderPass.DrawPrimitives(3, 1, 0, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _pipeline?.Dispose();
        _texture?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }
}
