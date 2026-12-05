// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Whether the application can use a camera. Many systems ask the person first.
/// </summary>
[PublicAPI]
public enum CameraPermission
{
    /// <summary>The person said no.</summary>
    Denied = SDL_CameraPermissionState.SDL_CAMERA_PERMISSION_STATE_DENIED,

    /// <summary>There's no answer yet.</summary>
    Pending = SDL_CameraPermissionState.SDL_CAMERA_PERMISSION_STATE_PENDING,

    /// <summary>The person said yes, or the system doesn't ask.</summary>
    Approved = SDL_CameraPermissionState.SDL_CAMERA_PERMISSION_STATE_APPROVED
}
