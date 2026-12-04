// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL.Testing.Tests.Game;

/// <summary>
///     Draws Matrices.shader.cs, cooked to the file at a path, over its window.
/// </summary>
internal sealed class MatrixGame(string shaderPath) : Application
{
    private Window _window = null!;
    private GpuDevice _device = null!;
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions { Title = "Matrices", Width = 320, Height = 40 };
        _window = CreateWindow(windowOptions);
        _device = CreateGpuDevice();
        var shader = File.ReadAllBytes(shaderPath);
        if (!_device.TryClaimWindow(_window) ||
            !_device.TryCreateGraphicsShader("Matrices", shader, GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !_device.TryCreateGraphicsShader("Matrices", shader, GpuGraphicsShaderStage.Fragment, out _fragmentShader))
        {
            throw new InvalidOperationException("The GPU device couldn't use the window or the shader.");
        }

        using var pipelineOptions = new GpuGraphicsPipelineOptions
        {
            VertexShader = _vertexShader,
            FragmentShader = _fragmentShader,
            PrimitiveType = GpuGraphicsPipelineVertexPrimitiveType.TriangleList
        };
        pipelineOptions.SetRenderTargetColor(_window.Swapchain!);
        if (!_device.TryCreateGraphicsPipeline(pipelineOptions, out _pipeline))
        {
            throw new InvalidOperationException("Creating the pipeline failed.");
        }
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        var commandBuffer = _device.GetCommandBuffer();
        if (commandBuffer.TryGetSwapchainTexture(_window, out var texture))
        {
            var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
            {
                Texture = texture,
                ClearColor = Rgba32F.Black,
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.Store
            });
            renderPass.BindPipeline(_pipeline!);
            commandBuffer.PushVertexShaderUniformData(MatrixUniforms.Create());
            commandBuffer.PushFragmentShaderUniformData(MatrixUniforms.Create());
            renderPass.DrawPrimitives(3, 1, 0, 0);
            renderPass.End();
        }

        commandBuffer.Submit();
    }

    protected override void OnExit()
    {
        _pipeline?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
        _device.ReleaseWindow(_window);
        _device.Dispose();
        _window.Dispose();
    }
}
