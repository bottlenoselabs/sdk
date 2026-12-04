// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.SDL;
using Microsoft.Extensions.Logging;

namespace Lava;

/// <summary>
///     Draws one shader over the whole window with SDL's GPU API: a triangle that covers it, and a fragment shader that's given
///     the time and the window's size.
/// </summary>
internal sealed partial class Game(ApplicationOptions options) : Application(options)
{
    private Window _window = null!;
    private GpuDevice? _device;
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private TimeSpan _time;

    /// <summary>
    ///     Gets the process's exit code: 1 if the shaders couldn't be loaded.
    /// </summary>
    public int ExitCode { get; private set; }

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions { Title = "Lava", Width = 960, Height = 600 };
        _window = CreateWindow(windowOptions);
        _device = CreateGpuDevice();
        if (!_device.TryClaimWindow(_window))
        {
            ExitWithError("The GPU device couldn't use the window.");
            return;
        }

        // Cooked by Assetyard from Assets/Raw/Shaders/Lava.hlsl. In Debug they're reloaded when they're cooked again, and so
        // is the pipeline: this code doesn't change
        if (!_device.TryLoadGraphicsShader("Shaders/Lava", GpuGraphicsShaderStage.Vertex, out _vertexShader) ||
            !_device.TryLoadGraphicsShader("Shaders/Lava", GpuGraphicsShaderStage.Fragment, out _fragmentShader))
        {
            ExitWithError("The shaders aren't cooked. Cook them with: dotnet run --project src/cs/production/Assetyard/Assetyard.Tool -- cook src/cs/games/Lava");
            return;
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
            ExitWithError("Creating the pipeline failed.");
        }
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Escape)
        {
            Exit();
        }
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        _time += deltaTime;
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        if (_device == null || _pipeline == null)
        {
            return;
        }

        var commandBuffer = _device.GetCommandBuffer();
        if (!commandBuffer.TryGetSwapchainTexture(_window, out var swapchainTexture))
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
        commandBuffer.PushFragmentShaderUniformData(new Vector4(
            (float)_time.TotalSeconds,
            _window.SizeInPixels.Width,
            _window.SizeInPixels.Height,
            0.0f));
        renderPass.DrawPrimitives(3, 1, 0, 0);
        renderPass.End();
        commandBuffer.Submit();
    }

    protected override void OnExit()
    {
        _pipeline?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
        _device?.ReleaseWindow(_window);
        _device?.Dispose();
        _window.Dispose();
    }

    private void ExitWithError(string message)
    {
        LogError(Logger, message);
        ExitCode = 1;
        Exit();
    }

    [LoggerMessage(LogLevel.Error, "{Message}")]
    private static partial void LogError(ILogger logger, string message);
}
