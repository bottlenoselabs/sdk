// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Modeling.Blender;

/// <summary>
///     How an <see cref="Animation" /> moves between its keyframes.
/// </summary>
public enum Interpolation
{
    /// <summary>
    ///     At the same speed from one keyframe to the next.
    /// </summary>
    Linear,

    /// <summary>
    ///     Along a smooth curve through the keyframes.
    /// </summary>
    Smooth,

    /// <summary>
    ///     Not at all: each keyframe holds until the next.
    /// </summary>
    Step
}
