// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Camera : NativeHandleTyped<SDL_Camera>
{
    private readonly Application _application;
    private readonly TestCamera? _testCamera;

    public CameraInfo Info { get; }

    public CameraPermission Permission
    {
        get
        {
            if (IsDisposed)
            {
                return CameraPermission.Pending;
            }

            return _testCamera?.Permission ?? (CameraPermission)SDL_GetCameraPermissionState(HandleTyped);
        }
    }

    internal Camera(
        Application application,
        CameraInfo info,
        SDL_Camera* handle,
        TestCamera? testCamera)
        : base(handle)
    {
        _application = application;
        _testCamera = testCamera;
        Info = info;
    }

    public bool TryGetFrame(out CameraFrame frame)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("Camera.TryGetFrame is for a camera that isn't disposed, and this one was disposed.");
            frame = default;
            return false;
        }

        var handle = _testCamera == null ? SDL_AcquireCameraFrame(HandleTyped, null) : _testCamera.TakeFrame();
        if (handle == null)
        {
            frame = default;
            return false;
        }

        frame = new CameraFrame(this, handle);
        return true;
    }

    internal void Release(SDL_Surface* frame)
    {
        if (_testCamera != null)
        {
            SDL_DestroySurface(frame);
        }
        else if (!IsDisposed)
        {
            SDL_ReleaseCameraFrame(HandleTyped, frame);
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            _application.Forget(this);
        }

        if (HandleTyped != null)
        {
            SDL_CloseCamera(HandleTyped);
        }

        base.Dispose(isDisposing);
    }
}
