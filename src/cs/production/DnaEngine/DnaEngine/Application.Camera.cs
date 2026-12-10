// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public abstract unsafe partial class Application
{
    private readonly List<Camera> _openCameras = [];
    private bool _isCameraInitialized;

    public Result<ImmutableArray<CameraInfo>> GetCameras()
    {
        if (TestSession != null)
        {
            return ImmutableArray.CreateRange(TestSession.Cameras.Select(static camera => camera.Info));
        }

        var initializeResult = InitializeCamera();
        if (initializeResult.IsError)
        {
            return initializeResult.Error;
        }

        int count;
        var ids = SDL_GetCameras(&count);
        if (ids == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_GetCameras));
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

    public Result<Camera> OpenCamera(CameraInfo info)
    {
        Camera camera;
        if (TestSession != null)
        {
            var testCamera = TestSession.Cameras.FirstOrDefault(testCamera => testCamera.Info.Id == info.Id);
            if (testCamera == null)
            {
                return new Error(ErrorCode.NotFound, $"There's no camera {info.Id} in the test.");
            }

            camera = new Camera(this, info, null, testCamera);
            testCamera.Open();
        }
        else
        {
            var initializeResult = InitializeCamera();
            if (initializeResult.IsError)
            {
                return initializeResult.Error;
            }

            var handle = SDL_OpenCamera(new SDL_CameraID { Data = (uint)info.Id }, null);
            if (handle == null)
            {
                return Error.NativeFunctionFailed(nameof(SDL_OpenCamera));
            }

            camera = new Camera(this, info, handle, null);
        }

        _openCameras.Add(camera);
        return camera;
    }

    protected virtual void OnCameraApproved(Camera camera)
    {
    }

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

    private Result InitializeCamera()
    {
        if (_isCameraInitialized)
        {
            return Result.Success;
        }

        if (!SDL_InitSubSystem(SDL_INIT_CAMERA))
        {
            return Error.NativeFunctionFailed(nameof(SDL_InitSubSystem));
        }

        _isCameraInitialized = true;
        return Result.Success;
    }
}
