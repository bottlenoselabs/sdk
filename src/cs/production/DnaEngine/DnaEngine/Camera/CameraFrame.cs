// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     One image of a camera. Dispose it soon, as the camera only has a few. See <see cref="Camera.TryGetFrame" />.
/// </summary>
[PublicAPI]
public readonly unsafe ref struct CameraFrame
{
    private readonly Camera _camera;
    private readonly SDL_Surface* _handle;

    /// <summary>
    ///     Gets the image. Don't use it after the frame is disposed.
    /// </summary>
    public Surface Surface { get; }

    internal CameraFrame(Camera camera, SDL_Surface* handle)
    {
        _camera = camera;
        _handle = handle;
        Surface = new Surface(handle, isOwned: false);
    }

    /// <summary>
    ///     Gives the image back to the camera.
    /// </summary>
    public void Dispose()
    {
        if (_camera != null)
        {
            Surface.Dispose();
            _camera.Release(_handle);
        }
    }
}
