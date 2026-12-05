// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

// Cameras
public abstract unsafe partial class Application
{
    private readonly List<Camera> _openCameras = [];
    private bool _isCameraInitialized;

    /// <summary>
    ///     Gets the cameras that are connected. This doesn't turn them on.
    /// </summary>
    /// <returns>The cameras. It's empty if there are none.</returns>
    /// <remarks>
    ///     <para>When a test runs the application, it only has cameras that the test connects, not the computer's.</para>
    /// </remarks>
    public ImmutableArray<CameraInfo> GetCameras()
    {
        if (TestSession != null)
        {
            return [.. TestSession.Cameras.Select(static camera => camera.Info)];
        }

        if (!TryInitializeCamera())
        {
            return [];
        }

        int count;
        var ids = SDL_GetCameras(&count);
        if (ids == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_GetCameras));
            return [];
        }

        var cameras = ImmutableArray.CreateBuilder<CameraInfo>(count);
        for (var i = 0; i < count; i++)
        {
            var name = CString.ToString(SDL_GetCameraName(ids[i]));
            cameras.Add(new CameraInfo((int)ids[i].Data, name, (CameraPosition)SDL_GetCameraPosition(ids[i])));
        }

        SDL_free(ids);
        return cameras.MoveToImmutable();
    }

    /// <summary>
    ///     Turns a camera on. If the system asks the person first, <see cref="OnCameraApproved" /> or <see cref="OnCameraDenied" /> is called
    ///     later.
    /// </summary>
    /// <param name="info">The camera, from <see cref="GetCameras" />.</param>
    /// <param name="camera">The camera, or <c>null</c> if it can't be opened.</param>
    /// <returns><c>true</c> if it's open; otherwise, <c>false</c>, such as when another program uses it.</returns>
    public bool TryOpenCamera(CameraInfo info, [NotNullWhen(true)] out Camera? camera)
    {
        camera = null;
        if (TestSession != null)
        {
            var testCamera = TestSession.Cameras.FirstOrDefault(testCamera => testCamera.Info.Id == info.Id);
            if (testCamera == null)
            {
                return false;
            }

            camera = new Camera(this, info, null, testCamera);
            testCamera.Open();
        }
        else
        {
            if (!TryInitializeCamera())
            {
                return false;
            }

            var handle = SDL_OpenCamera(new SDL_CameraID { Data = (uint)info.Id }, null);
            if (handle == null)
            {
                Error.NativeFunctionFailed(nameof(SDL_OpenCamera));
                return false;
            }

            camera = new Camera(this, info, handle, null);
        }

        _openCameras.Add(camera);
        return true;
    }

    /// <summary>
    ///     Called when a camera that's open can be used: the person said yes, or the system doesn't ask.
    /// </summary>
    /// <param name="camera">The camera.</param>
    protected virtual void OnCameraApproved(Camera camera)
    {
    }

    /// <summary>
    ///     Called when a camera that's open can't be used, because the person said no. It never has images then.
    /// </summary>
    /// <param name="camera">The camera.</param>
    protected virtual void OnCameraDenied(Camera camera)
    {
    }

    internal void Forget(Camera camera)
    {
        _openCameras.Remove(camera);
    }

    private void HandleCameraEvent(in SDL_CameraDeviceEvent cameraEvent)
    {
        var id = (int)cameraEvent.which.Data;

        // It can be closed by now. SDL opens a camera only once, so there's one at most
        var camera = _openCameras.Find(camera => camera.Info.Id == id);
        if (camera == null)
        {
            return;
        }

        if (cameraEvent.type == SDL_EventType.SDL_EVENT_CAMERA_DEVICE_APPROVED)
        {
            OnCameraApproved(camera);
        }
        else
        {
            OnCameraDenied(camera);
        }
    }

    // Only for games that use it
    private bool TryInitializeCamera()
    {
        if (!_isCameraInitialized)
        {
            _isCameraInitialized = SDL_InitSubSystem(SDL_INIT_CAMERA);
            if (!_isCameraInitialized)
            {
                Error.NativeFunctionFailed(nameof(SDL_InitSubSystem));
            }
        }

        return _isCameraInitialized;
    }
}
