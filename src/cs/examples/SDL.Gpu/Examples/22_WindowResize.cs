// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class WindowResize(Game game) : GpuExample(game)
{
    private static readonly Size[] Sizes =
    [
        new() { Width = 640, Height = 480 },
        new() { Width = 1280, Height = 720 },
        new() { Width = 1024, Height = 1024 },
        new() { Width = 1600, Height = 900 },
        new() { Width = 1920, Height = 1080 },
        new() { Width = 3200, Height = 1800 },
        new() { Width = 3840, Height = 2160 }
    ];

    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private int _index;

    public override string Status => $"{Sizes[_index].Width} x {Sizes[_index].Height} (Left and Right), and it is {Window.Size.Width} x {Window.Size.Height}";

    public override bool TryStart()
    {
        if (!Device.LoadGraphicsShader("Shaders/BasicTriangle", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.LoadGraphicsShader("Shaders/BasicTriangle", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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
        return Device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _pipeline);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Left)
        {
            _index = (_index + Sizes.Length - 1) % Sizes.Length;
        }
        else if (e.Key == KeyboardKey.Right)
        {
            _index = (_index + 1) % Sizes.Length;
        }
        else
        {
            return;
        }

        SetWindowSize(Sizes[_index]);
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

        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(_pipeline);
        renderPass.DrawPrimitives(3, 1, 0, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        SetWindowSize(Sizes[0]);
        _pipeline?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
    }

    private void SetWindowSize(Size size)
    {
        _ = Window.SetSize(size.Width, size.Height);
        _ = Window.Center();
    }
}
