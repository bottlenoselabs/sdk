// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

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
        var windowResult = CreateWindow(windowOptions);
        if (!windowResult.TryGetValue(out var window))
        {
            throw new InvalidOperationException(windowResult.Error.Message);
        }

        _window = window;
        var deviceResult = CreateGpuDevice();
        if (!deviceResult.TryGetValue(out var device))
        {
            throw new InvalidOperationException(deviceResult.Error.Message);
        }

        Device = device;
        var shader = File.ReadAllBytes(shaderPath);
        if (Device.ClaimWindow(_window).IsError ||
            !Device.CreateGraphicsShader(Path.GetFileNameWithoutExtension(shaderPath), shader, GpuGraphicsShaderStage.Vertex).TryGetValue(out _vertexShader) ||
            !Device.CreateGraphicsShader(Path.GetFileNameWithoutExtension(shaderPath), shader, GpuGraphicsShaderStage.Fragment).TryGetValue(out _fragmentShader))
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
        OnCreatePipeline(pipelineOptions);
        if (!Device.CreateGraphicsPipeline(pipelineOptions).TryGetValue(out _pipeline))
        {
            throw new InvalidOperationException("Creating the pipeline failed.");
        }
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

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

    protected virtual void OnCreatePipeline(GpuGraphicsPipelineOptions options)
    {
    }

    protected abstract void OnDraw(GpuCommandBuffer commandBuffer, GpuRenderPass renderPass);

    protected GpuDataBuffer CreateBuffer<T>(T[] items, GpuDataBufferUsages usages)
        where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes<T>(items);
        if (!Device.CreateDataBuffer<T>(items.Length, usages: usages).TryGetValue(out var buffer) ||
            !Device.CreateUploadTransferBuffer(bytes.Length).TryGetValue(out var transferBuffer))
        {
            throw new InvalidOperationException("Creating a buffer failed.");
        }

        using (transferBuffer)
        {
            bytes.CopyTo(transferBuffer.MapAsSpan());
            transferBuffer.Unmap();
            if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
            {
                throw new InvalidOperationException("Getting a command buffer failed.");
            }

            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.UploadToDataBuffer(transferBuffer, 0, buffer, 0, bytes.Length);
                copyPass.End();
            }

            commandBuffer.Submit();
        }

        return buffer;
    }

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
