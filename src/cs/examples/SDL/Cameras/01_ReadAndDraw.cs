// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;
using Microsoft.Extensions.Logging;

namespace Examples.SDL.Cameras;

internal sealed partial class ReadAndDraw(Game game) : RendererExample(game)
{
    private readonly Size _windowSize = game.Window.Size;
    private Camera? _camera;
    private Texture? _texture;

    public override bool TryStart()
    {
        if (!Game.GetCameras().TryGetValue(out var cameras))
        {
            return false;
        }

        if (cameras.IsEmpty)
        {
            LogNoCamera(Game.Logger);
            return false;
        }

        return Game.OpenCamera(cameras[0]).TryGetValue(out _camera);
    }

    public override void OnStop()
    {
        _camera?.Dispose();
        if (_texture != null)
        {
            _texture.Dispose();
            _ = Game.Window.SetSize(_windowSize.Width, _windowSize.Height);
        }
    }

    public override void OnCameraApproved(Camera camera)
    {
        LogApproved(Game.Logger);
    }

    public override void OnCameraDenied(Camera camera)
    {
        LogDenied(Game.Logger);
        Game.FailExample();
    }

    public override void OnDraw()
    {
        if (_camera!.TryGetFrame(out var frame))
        {
            using (frame)
            {
                var image = frame.Surface;
                if (_texture == null)
                {
                    CreateTexture(image);
                }

                _texture?.Update(image);
            }
        }

        Renderer.DrawColor = new Rgba8U(0x99, 0x99, 0x99, 255);
        Renderer.Clear();
        if (_texture != null)
        {
            Renderer.RenderTexture(_texture);
        }

        Renderer.Present();
    }

    private void CreateTexture(Surface image)
    {
        _ = Game.Window.SetSize(image.Width, image.Height);
        Renderer.SetLogicalSize(image.Width, image.Height);
        _ = Renderer.CreateTexture(image.Width, image.Height, TextureAccess.Streaming, image.PixelFormat).TryGetValue(out _texture);
    }

    [LoggerMessage(LogLevel.Error, "Couldn't find any camera devices! Please connect a camera and try again.")]
    private static partial void LogNoCamera(ILogger logger);

    [LoggerMessage(LogLevel.Information, "Camera use approved by user!")]
    private static partial void LogApproved(ILogger logger);

    [LoggerMessage(LogLevel.Error, "Camera use denied by user!")]
    private static partial void LogDenied(ILogger logger);
}
