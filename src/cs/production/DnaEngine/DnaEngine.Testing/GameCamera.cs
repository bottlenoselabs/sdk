// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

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

    public void Approve()
    {
        SetPermission(isApproved: true);
    }

    public void Deny()
    {
        SetPermission(isApproved: false);
    }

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
