// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Editor;
using bottlenoselabs.SDL;
using Microsoft.Extensions.Logging;

namespace Lava;

internal sealed partial class Game(ApplicationOptions options) : Application(options)
{
    private Window _window = null!;
    private GpuDevice? _device;
    private GpuGraphicsShader? _vertexShader;
    private GpuGraphicsShader? _fragmentShader;
    private GpuGraphicsPipeline? _pipeline;
    private GameEditor? _editor;
    private Entity _lava;

    public int ExitCode { get; private set; }

    protected override void OnStart()
    {
        _lava = World.Create(new ShaderTime(TimeSpan.Zero), new StringName("Lava"u8));
        World.AddSystem(new AdvanceShaderTimeSystem());

        using var windowOptions = new WindowOptions { Title = "Lava", Width = 960, Height = 600 };
        var windowResult = CreateWindow(windowOptions);
        if (!windowResult.TryGetValue(out var window))
        {
            ExitWithError(windowResult.Error.Message);
            return;
        }

        _window = window;
        var deviceResult = CreateGpuDevice();
        if (!deviceResult.TryGetValue(out _device))
        {
            ExitWithError(deviceResult.Error.Message);
            return;
        }

        if (_device.ClaimWindow(_window).IsError)
        {
            ExitWithError("The GPU device couldn't use the window.");
            return;
        }

        if (!_device.LoadGraphicsShader("Shaders/Lava", GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !_device.LoadGraphicsShader("Shaders/Lava", GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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
        if (!_device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _pipeline))
        {
            ExitWithError("Creating the pipeline failed.");
            return;
        }

        if (GameEditor.Create(_device, _window, new GameEditorOptions { IsModelViewerCollapsed = true }).TryGetValue(out _editor))
        {
            _editor.IsShown = false;
            _editor.SelectedEntity = _lava;
        }
    }

    protected override bool OnPreviewEvent(in Interop.SDL_Event e)
    {
        return _editor?.HandleEvent(e) == true;
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key == KeyboardKey.Escape)
        {
            Exit();
        }
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        if (_device == null || _pipeline == null)
        {
            return;
        }

        _editor?.BeginFrame(deltaTime);
        if (!_device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (commandBuffer.TryGetSwapchainTexture(_window, out var swapchainTexture))
        {
            DrawLava(commandBuffer, swapchainTexture, _pipeline);
        }

        _editor?.Draw(commandBuffer, swapchainTexture);
        commandBuffer.Submit();
    }

    protected override void OnExit()
    {
        _editor?.Dispose();
        _pipeline?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
        _device?.ReleaseWindow(_window);
        _device?.Dispose();
        _window?.Dispose();
    }

    private void DrawLava(
        GpuCommandBuffer commandBuffer,
        GpuTexture swapchainTexture,
        GpuGraphicsPipeline pipeline)
    {
        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.BindPipeline(pipeline);
        var time = World.Get<ShaderTime>(_lava).Value;
        commandBuffer.PushFragmentShaderUniformData(new LavaUniforms(
            (float)time.TotalSeconds,
            new Vector2(_window.SizeInPixels.Width, _window.SizeInPixels.Height)));
        renderPass.DrawPrimitives(3, 1, 0, 0);
        renderPass.End();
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
