// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines when a window shows the frames that are drawn into it.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="GpuPresentMode" /> is blittable to the C `SDL_GPUPresentMode` enum found in `SDL_gpu`.
///     </para>
/// </remarks>
[PublicAPI]
public enum GpuPresentMode
{
    /// <summary>
    ///     Frames wait for the screen, and each of them is shown. All systems support it.
    /// </summary>
    VSync = 0,

    /// <summary>
    ///     Frames are shown at once, also while the screen is in the middle of another one, so a part of each can be visible. It's the fastest.
    /// </summary>
    Immediate = 1,

    /// <summary>
    ///     Frames wait for the screen, but a new one replaces the one that waits, so it's shown sooner than with <see cref="VSync" />.
    /// </summary>
    Mailbox = 2
}
