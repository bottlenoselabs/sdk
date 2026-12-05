// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A camera that's connected, from <see cref="Application.GetCameras" />. Open it with <see cref="Application.TryOpenCamera" />.
/// </summary>
/// <param name="Id">The ID, which is another one when the camera is connected again.</param>
/// <param name="Name">The name.</param>
/// <param name="Position">Where the camera is.</param>
[PublicAPI]
public readonly record struct CameraInfo(
    int Id,
    string Name,
    CameraPosition Position);
