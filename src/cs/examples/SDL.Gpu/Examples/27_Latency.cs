// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

internal sealed class Latency(Game game) : GpuExample(game)
{
    private static readonly Vector2 ImagePoint = new(1, 5);

    private GpuTexture? _image;
    private bool _isMouseMoving;
    private int _mouseX = 1;

    public override string Status
    {
        get
        {
            var mouse = _isMouseMoving ? "the example moves the mouse" : "you move the mouse";
            var size = Window.IsFullscreen ? "full screen" : "in a window";
            return $"{mouse} (Left and Right), {Device.AllowedFramesInFlight} frames in flight (Down), {size} (Up)";
        }
    }

    public override bool TryStart()
    {
        return Game.TryLoadTexture("Images/latency.bmp", out _image);
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.Key is KeyboardKey.Left or KeyboardKey.Right)
        {
            _isMouseMoving = !_isMouseMoving;
        }
        else if (e.Key == KeyboardKey.Down)
        {
            _ = Device.SetAllowedFramesInFlight((Device.AllowedFramesInFlight % 3) + 1);
        }
        else if (e.Key == KeyboardKey.Up)
        {
            _ = Window.SetFullscreen(!Window.IsFullscreen);
        }
    }

    public override void OnDraw()
    {
        if (!Device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (!commandBuffer.TryGetSwapchainTexture(Window, out var swapchainTexture))
        {
            commandBuffer.Submit();
            return;
        }

        var mousePosition = Window.GetMousePosition();
        if (_isMouseMoving)
        {
            mousePosition.X = _mouseX;
            Window.MoveMouse(mousePosition);
            _mouseX = _mouseX >= swapchainTexture.Width - _image!.Width ? 1 : _mouseX + 1;
        }

        commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = swapchainTexture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        }).End();

        var position = mousePosition - ImagePoint;
        var lastPosition = new Vector2(swapchainTexture.Width - _image!.Width, swapchainTexture.Height - _image.Height);
        if (Vector2.Clamp(position, Vector2.Zero, lastPosition) == position)
        {
            commandBuffer.BlitTexture(new GpuBlitInfo
            {
                Source = new GpuBlitInfoTextureRegion
                {
                    Texture = _image,
                    Bounds = new Rectangle { Width = _image.Width, Height = _image.Height }
                },
                Destination = new GpuBlitInfoTextureRegion
                {
                    Texture = swapchainTexture,
                    Bounds = new Rectangle { X = (int)position.X, Y = (int)position.Y, Width = _image.Width, Height = _image.Height }
                },
                LoadOperation = GpuRenderTargetLoadOperation.Load,
                FilterMode = GpuSamplerFilterMode.Nearest
            });
        }

        commandBuffer.Submit();
    }

    public override void OnStop()
    {
        _ = Device.SetAllowedFramesInFlight(2);
        if (Window.IsFullscreen)
        {
            _ = Window.SetFullscreen(false);
        }

        _image?.Dispose();
    }
}
