// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from Examples/Latency.c of SDL_gpu_examples: see README.md
using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Gpu.Examples;

/// <summary>
///     Shows how many frames it takes until the screen has what's drawn. It draws colored stripes under the mouse cursor, which the operating
///     system draws without that delay. Left and Right let the example move the mouse by one pixel in each frame. The stripe right above the
///     cursor's point is the result then.
/// </summary>
/// <remarks>
///     Gray is -1 frames, white 0, green 1, yellow 2, red 3, cyan 4, purple 5 and blue 6. It can be less than 0 when the screen shows parts of
///     two frames, as the cursor only moves between frames.
/// </remarks>
internal sealed class Latency(Game game) : GpuExample(game)
{
    // Where the cursor's point is in the image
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
            // From 1 to 3, and then 1 again
            _ = Device.TrySetAllowedFramesInFlight((Device.AllowedFramesInFlight % 3) + 1);
        }
        else if (e.Key == KeyboardKey.Up)
        {
            _ = Window.TrySetFullscreen(!Window.IsFullscreen);
        }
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

        // Only now, because getting the texture can wait, and the mouse could have moved in that time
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

        // A blit can't go over the edges of the window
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
        // For the other examples
        _ = Device.TrySetAllowedFramesInFlight(2);
        if (Window.IsFullscreen)
        {
            _ = Window.TrySetFullscreen(false);
        }

        _image?.Dispose();
    }
}
