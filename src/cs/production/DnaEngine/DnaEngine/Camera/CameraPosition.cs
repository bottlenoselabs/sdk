// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public enum CameraPosition
{
    Unknown = SDL_CameraPosition.SDL_CAMERA_POSITION_UNKNOWN,

    Front = SDL_CameraPosition.SDL_CAMERA_POSITION_FRONT_FACING,

    Back = SDL_CameraPosition.SDL_CAMERA_POSITION_BACK_FACING
}
