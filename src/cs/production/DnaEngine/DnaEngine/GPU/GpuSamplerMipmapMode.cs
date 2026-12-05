// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines how a sampler uses the mipmap levels of a texture, which are smaller versions of it for when it's drawn small.
/// </summary>
[PublicAPI]
public enum GpuSamplerMipmapMode
{
    /// <summary>
    ///     Reads the level with the closest size. Where it changes, there can be a visible line.
    /// </summary>
    Nearest,

    /// <summary>
    ///     Mixes the two levels with the closest sizes, so there's no line.
    /// </summary>
    Linear
}
