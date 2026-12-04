// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.SDL;

namespace SdlExamples.More;

/// <summary>
///     Makes one color of an image transparent. That's how old games did it, and it's still good for images that can't have transparent pixels.
/// </summary>
internal sealed class ColorKeying(Game game) : Example(game)
{
    private const int Scale = 12;
    private const int RobotWidth = Robot.Width * Scale;
    private const int RobotHeight = Robot.Height * Scale;
    private const int GroundY = 400;

    private static readonly Rgba8U SkyColor = new(135, 206, 235, 255);
    private static readonly Rgba8U GroundColor = new(90, 140, 70, 255);

    private Texture? _original;
    private Texture? _keyed;

    public override bool TryStart()
    {
        if (!Game.FileSystem.TryLoadImage("Images/robot.png", out var surface))
        {
            return false;
        }

        using (surface)
        {
            _original = Renderer.CreateTextureFrom(surface);

            // A texture gets the key of its surface, so this is before the texture is made
            surface.ColorKey = Rgb8U.Magenta;
            _keyed = Renderer.CreateTextureFrom(surface);
        }

        _original.ScaleMode = ScaleMode.Nearest;
        _keyed.ScaleMode = ScaleMode.Nearest;
        return true;
    }

    public override void OnStop()
    {
        _original?.Dispose();
        _keyed?.Dispose();
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = SkyColor;
        Renderer.Clear();
        Renderer.DrawColor = GroundColor;
        Renderer.RenderRectangleFill(new RectangleF(0, GroundY, Width, Height - GroundY));

        DrawRobot(_original!, "The image", Width / 4);
        DrawRobot(_keyed!, "With magenta as its color key", Width * 3 / 4);
        Renderer.Present();
    }

    private void DrawRobot(
        Texture texture,
        string text,
        int centerX)
    {
        var target = new RectangleF(centerX - (RobotWidth / 2), GroundY - RobotHeight, RobotWidth, RobotHeight);
        Renderer.RenderTexture(texture, Robot.GetFrameRectangle(0), target);
        Renderer.DrawColor = Rgba8U.Black;
        DrawCenteredText(text, centerX, GroundY + 30);
    }
}
