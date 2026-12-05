// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/ClearScreenMultiWindow.c of SDL_gpu_examples: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Fills two windows, each with its own color, with one GPU device.
/// </summary>
internal sealed class ClearScreenMultiWindow(Game game) : GpuExample(game)
{
    private Window? _secondWindow;

    public override bool TryStart()
    {
        using var windowOptions = new WindowOptions { Title = "Second window", Width = 640, Height = 480, IsResizable = false };
        _secondWindow = Game.CreateWindow(windowOptions);
        return Device.TryClaimWindow(_secondWindow);
    }

    public override void OnDraw()
    {
        // One command buffer can draw into several windows. They're shown when it's submitted
        var commandBuffer = Device.GetCommandBuffer();
        Clear(commandBuffer, Window, new Rgba32F(0.3f, 0.4f, 0.5f, 1));
        Clear(commandBuffer, _secondWindow!, new Rgba32F(1, 0.5f, 0.6f, 1));
        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        if (_secondWindow != null)
        {
            Device.ReleaseWindow(_secondWindow);
            _secondWindow.Dispose();
        }
    }

    private static void Clear(
        GpuCommandBuffer commandBuffer,
        Window window,
        Rgba32F color)
    {
        if (!commandBuffer.TryGetSwapchainTexture(window, out var swapchainTexture))
        {
            return;
        }

        var renderPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = color,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        renderPass.End();
    }
}
