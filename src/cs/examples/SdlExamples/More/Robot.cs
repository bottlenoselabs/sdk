// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using bottlenoselabs.SDL;

namespace SdlExamples.More;

/// <summary>
///     A robot that walks to the right, for several examples. All of its pictures are in one image: see <see cref="SpriteSheets" />.
/// </summary>
internal sealed class Robot(Texture sheet) : IDisposable
{
    /// <summary>
    ///     The size of one picture in pixels.
    /// </summary>
    public const int Width = 16;

    /// <inheritdoc cref="Width" />
    public const int Height = 20;

    public const int FramesCount = 4;

    private const int FramesPerSecond = 8;

    /// <summary>
    ///     Gets the image with all pictures, from left to right.
    /// </summary>
    public Texture Sheet { get; } = sheet;

    public static bool TryLoad(Game game, [NotNullWhen(true)] out Robot? robot)
    {
        robot = null;
        if (!game.FileSystem.TryLoadImage("Images/robot.png", out var surface))
        {
            return false;
        }

        using (surface)
        {
            // What's magenta is transparent: see ColorKeying. Large pixels have sharp edges
            surface.ColorKey = Rgb8U.Magenta;
            var sheet = game.Window.Renderer!.CreateTextureFrom(surface);
            sheet.ScaleMode = ScaleMode.Nearest;
            robot = new Robot(sheet);
            return true;
        }
    }

    /// <summary>
    ///     Gets the number of the picture to show after it has walked for some time.
    /// </summary>
    public static int GetFrame(TimeSpan time)
    {
        return (int)(time.TotalSeconds * FramesPerSecond) % FramesCount;
    }

    /// <summary>
    ///     Gets where a picture is in <see cref="Sheet" />.
    /// </summary>
    public static RectangleF GetFrameRectangle(int frame)
    {
        return new RectangleF(frame * Width, 0, Width, Height);
    }

    public void Dispose()
    {
        Sheet.Dispose();
    }
}
