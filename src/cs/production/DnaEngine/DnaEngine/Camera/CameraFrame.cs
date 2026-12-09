// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly unsafe ref struct CameraFrame
{
    private readonly Camera _camera;
    private readonly SDL_Surface* _handle;

    public Surface Surface { get; }

    internal CameraFrame(Camera camera, SDL_Surface* handle)
    {
        _camera = camera;
        _handle = handle;
        Surface = new Surface(handle, isOwned: false);
    }

    public void Dispose()
    {
        if (_camera != null)
        {
            Surface.Dispose();
            _camera.Release(_handle);
        }
    }
}
