// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Where a camera is on a phone or a laptop.
/// </summary>
[PublicAPI]
public enum CameraPosition
{
    /// <summary>It isn't known, as for most cameras of computers.</summary>
    Unknown = SDL_CameraPosition.SDL_CAMERA_POSITION_UNKNOWN,

    /// <summary>On the side of the screen.</summary>
    Front = SDL_CameraPosition.SDL_CAMERA_POSITION_FRONT_FACING,

    /// <summary>On the side that's away from the person.</summary>
    Back = SDL_CameraPosition.SDL_CAMERA_POSITION_BACK_FACING
}
