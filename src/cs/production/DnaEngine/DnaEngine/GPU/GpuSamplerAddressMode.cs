// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines how texture coordinates (UV coordinates or UVW coordinates) outside the [0, 1) range are handled when
///     sampling.
/// </summary>
public enum GpuSamplerAddressMode
{
    /// <summary>
    ///     The texture starts again.
    /// </summary>
    Repeat = 0,

    /// <summary>
    ///     The texture starts again, flipped each time, so that its sides fit.
    /// </summary>
    MirroredRepeat = 1,

    /// <summary>
    ///     The color at the texture's edge goes on.
    /// </summary>
    ClampToEdge = 2
}
