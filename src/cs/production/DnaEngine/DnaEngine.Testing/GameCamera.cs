// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

/// <summary>
///     A camera that's connected to a game, from <see cref="GameDriver.ConnectCamera" />. It only has the images that the test gives it.
/// </summary>
[PublicAPI]
public sealed class GameCamera
{
    private const int BytesPerPixel = 4;

    private readonly GameDriver _driver;
    private readonly int _id;

    internal GameCamera(GameDriver driver, int id)
    {
        _driver = driver;
        _id = id;
    }

    /// <summary>
    ///     Lets the game use the camera, as if someone said yes. Until then it has no images for the game.
    /// </summary>
    public void Approve()
    {
        SetPermission(isApproved: true);
    }

    /// <summary>
    ///     Doesn't let the game use the camera, as if someone said no.
    /// </summary>
    public void Deny()
    {
        SetPermission(isApproved: false);
    }

    /// <summary>
    ///     Gives the game an image, for the next time that it asks. If there are several, it gets them one by one.
    /// </summary>
    /// <param name="width">The width in pixels. Use the same size for all images, as a real camera does.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="pixels">The pixels, in rows from the top: red, green, blue and alpha, a byte each.</param>
    /// <exception cref="ArgumentException">There's another number of pixels than the size has.</exception>
    public void AddFrame(
        int width,
        int height,
        ReadOnlyMemory<byte> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (pixels.Length != width * height * BytesPerPixel)
        {
            throw new ArgumentException($"There are {pixels.Length} bytes instead of {width * height * BytesPerPixel}.", nameof(pixels));
        }

        _driver.SendInput(
            TestCommand.CameraFrame,
            _id,
            writer =>
            {
                writer.Write(width);
                writer.Write(height);
                writer.Write(pixels.Span);
            });
    }

    private void SetPermission(bool isApproved)
    {
        _driver.SendInput(TestCommand.CameraPermission, _id, writer => writer.Write(isApproved));
    }
}
