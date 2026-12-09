// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public enum CameraPermission
{
    Denied = SDL_CameraPermissionState.SDL_CAMERA_PERMISSION_STATE_DENIED,

    Pending = SDL_CameraPermissionState.SDL_CAMERA_PERMISSION_STATE_PENDING,

    Approved = SDL_CameraPermissionState.SDL_CAMERA_PERMISSION_STATE_APPROVED
}
