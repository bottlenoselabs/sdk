// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A camera that's on, from <see cref="Application.TryOpenCamera" />. Dispose it to turn it off.
/// </summary>
/// <remarks>
///     <para>
///         On macOS, an application needs a text that says what it uses the camera for. Set <c>GameAppCameraUsageDescription</c> in the project.
///     </para>
/// </remarks>
[PublicAPI]
public sealed unsafe class Camera : NativeHandleTyped<SDL_Camera>
{
    private readonly Application _application;
    private readonly TestCamera? _testCamera;

    /// <summary>
    ///     Gets which camera it is.
    /// </summary>
    public CameraInfo Info { get; }

    /// <summary>
    ///     Gets whether the application can use the camera. There are no images before it's <see cref="CameraPermission.Approved" />.
    /// </summary>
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

    /// <summary>
    ///     Gets the next image, if there's a new one. Images have the size and pixel format that the camera likes best, which can be one that
    ///     only a <see cref="Texture" /> understands: see <see cref="Texture.Update(Surface)" />.
    /// </summary>
    /// <param name="frame">
    ///     The image. Dispose it before the next one:
    ///     <code>
    ///         if (camera.TryGetFrame(out var frame))
    ///         {
    ///             using (frame)
    ///             {
    ///                 texture.Update(frame.Surface);
    ///             }
    ///         }
    ///     </code>
    /// </param>
    /// <returns>
    ///     <c>true</c> if there's one; otherwise, <c>false</c>, which is usual, as a game has more frames in a second than a camera.
    /// </returns>
    public bool TryGetFrame(out CameraFrame frame)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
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

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            _application.Forget(this);
        }

        // A test's camera has none
        if (HandleTyped != null)
        {
            SDL_CloseCamera(HandleTyped);
        }

        base.Dispose(isDisposing);
    }
}
