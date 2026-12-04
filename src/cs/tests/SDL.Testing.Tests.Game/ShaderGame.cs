// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.SDL.Testing.Tests.Game;

/// <summary>
///     Draws a shader, cooked to the file at a path, over its window.
/// </summary>
internal abstract class ShaderGame(string shaderPath) : Application
{
    private Window _window = null!;
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;

    protected GpuDevice Device { get; private set; } = null!;

    protected virtual int VertexCount => 3;

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions { Title = Path.GetFileNameWithoutExtension(shaderPath), Width = 320, Height = 40 };
        _window = CreateWindow(windowOptions);
        Device = CreateGpuDevice();
        var shader = File.ReadAllBytes(shaderPath);
        if (!Device.TryClaimWindow(_window) ||
            !Device.TryCreateGraphicsShader(Path.GetFileNameWithoutExtension(shaderPath), shader, GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !Device.TryCreateGraphicsShader(Path.GetFileNameWithoutExtension(shaderPath), shader, GpuGraphicsShaderStage.Fragment, out _fragmentShader))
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
        if (!Device.TryCreateGraphicsPipeline(pipelineOptions, out _pipeline))
        {
            throw new InvalidOperationException("Creating the pipeline failed.");
        }
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        var commandBuffer = Device.GetCommandBuffer();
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
            OnDraw(commandBuffer, renderPass);
            renderPass.DrawPrimitives(VertexCount, 1, 0, 0);
            renderPass.End();
        }

        commandBuffer.Submit();
    }

    /// <summary>
    ///     Gives the shader what it needs, before it's drawn.
    /// </summary>
    protected abstract void OnDraw(GpuCommandBuffer commandBuffer, GpuRenderPass renderPass);

    protected override void OnExit()
    {
        _pipeline?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
        Device.ReleaseWindow(_window);
        Device.Dispose();
        _window.Dispose();
    }
}
