// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

// ReSharper disable InconsistentNaming
/// <summary>
///     Defines the texture format and colorspace of the swapchain textures.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="GpuSwapchainComposition" /> is blittable to the C `SDL_GPUSwapchainComposition` enum found in `SDL_gpu`.
///     </para>
/// </remarks>
[PublicAPI]
public enum GpuSwapchainComposition
{
    /// <summary>
    ///     8 bits for each color, in sRGB, as in most images. All systems support it.
    /// </summary>
    SDR = 0,

    /// <summary>
    ///     The same as <see cref="SDR" /> on the screen, but shaders give it linear colors, and the GPU makes them sRGB.
    /// </summary>
    SDRLinear = 1,

    /// <summary>
    ///     Linear colors with 16 bits each, where 1 is white and more is brighter, as far as the screen can show it.
    /// </summary>
    HDRExtendedLinear = 2,

    /// <summary>
    ///     10 bits for each color, in the BT.2020 color space and the ST 2084 encoding (PQ), which is for up to 10,000 nits. Shaders have to
    ///     convert their colors to it.
    /// </summary>
    HDR10ST2084 = 3
}
