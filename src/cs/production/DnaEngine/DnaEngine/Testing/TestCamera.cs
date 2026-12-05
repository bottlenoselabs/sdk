// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A camera that a test connects. SDL has none that isn't real, so the game gets its images from here.
/// </summary>
internal sealed unsafe class TestCamera(int id) : IDisposable
{
    private readonly Queue<IntPtr> _frames = [];
    private bool _isOpen;

    public CameraInfo Info { get; } = new(id, "Test camera", CameraPosition.Front);

    public CameraPermission Permission { get; private set; } = CameraPermission.Pending;

    public void Open()
    {
        _isOpen = true;
        SendPermission();
    }

    public void SetPermission(bool isApproved)
    {
        Permission = isApproved ? CameraPermission.Approved : CameraPermission.Denied;
        SendPermission();
    }

    public void AddFrame(
        int width,
        int height,
        byte[] pixels)
    {
        // The bytes are red, green, blue and alpha
        var surface = SDL_CreateSurface(width, height, SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888);
        if (surface == null)
        {
            throw new InvalidOperationException($"The camera can't have this image: {Error.GetMessage()}");
        }

        var rowSize = width * sizeof(Rgba8U);
        for (var y = 0; y < height; y++)
        {
            var row = new Span<byte>((byte*)surface->pixels + (y * surface->pitch), rowSize);
            pixels.AsSpan(y * rowSize, rowSize).CopyTo(row);
        }

        _frames.Enqueue((IntPtr)surface);
    }

    public SDL_Surface* TakeFrame()
    {
        return Permission == CameraPermission.Approved && _frames.TryDequeue(out var frame) ? (SDL_Surface*)frame : null;
    }

    public void Dispose()
    {
        while (_frames.TryDequeue(out var frame))
        {
            SDL_DestroySurface((SDL_Surface*)frame);
        }
    }

    // As SDL does, for a camera that's open, also when the answer was there before
    private void SendPermission()
    {
        if (!_isOpen || Permission == CameraPermission.Pending)
        {
            return;
        }

        var e = default(SDL_Event);
        e.cdevice.type = Permission == CameraPermission.Approved
            ? SDL_EventType.SDL_EVENT_CAMERA_DEVICE_APPROVED
            : SDL_EventType.SDL_EVENT_CAMERA_DEVICE_DENIED;
        e.cdevice.which.Data = (uint)Info.Id;
        TestInput.Push(ref e);
    }
}
