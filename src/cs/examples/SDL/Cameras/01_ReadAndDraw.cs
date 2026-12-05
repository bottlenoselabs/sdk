// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/camera/01-read-and-draw of SDL: see README.md
using bottlenoselabs.DnaEngine;
using Microsoft.Extensions.Logging;

namespace Examples.SDL.Cameras;

/// <summary>
///     Shows what the first camera sees, in a window of the same size.
/// </summary>
internal sealed partial class ReadAndDraw(Game game) : RendererExample(game)
{
    private readonly Size _windowSize = game.Window.Size;
    private Camera? _camera;
    private Texture? _texture;

    public override bool TryStart()
    {
        var cameras = Game.GetCameras();
        if (cameras.IsEmpty)
        {
            LogNoCamera(Game.Logger);
            return false;
        }

        return Game.TryOpenCamera(cameras[0], out _camera);
    }

    public override void OnStop()
    {
        _camera?.Dispose();
        if (_texture != null)
        {
            _texture.Dispose();
            _ = Game.Window.TrySetSize(_windowSize.Width, _windowSize.Height);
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

                // The size and the format are only known now
                _texture ??= CreateTexture(image);
                _texture.Update(image);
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

    private Texture CreateTexture(Surface image)
    {
        _ = Game.Window.TrySetSize(image.Width, image.Height);
        Renderer.SetLogicalSize(image.Width, image.Height);
        return Renderer.CreateTexture(image.Width, image.Height, TextureAccess.Streaming, image.PixelFormat);
    }

    [LoggerMessage(LogLevel.Error, "Couldn't find any camera devices! Please connect a camera and try again.")]
    private static partial void LogNoCamera(ILogger logger);

    [LoggerMessage(LogLevel.Information, "Camera use approved by user!")]
    private static partial void LogApproved(ILogger logger);

    [LoggerMessage(LogLevel.Error, "Camera use denied by user!")]
    private static partial void LogDenied(ILogger logger);
}
