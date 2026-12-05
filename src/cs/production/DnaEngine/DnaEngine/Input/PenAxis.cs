// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines what a pen measures, other than its position. Most pens only have some of them.
/// </summary>
[PublicAPI]
public enum PenAxis
{
    /// <summary>
    ///     How hard it's pressed, from 0 to 1.
    /// </summary>
    Pressure = 0,

    /// <summary>
    ///     How far it leans to the right, in degrees from -90 to 90.
    /// </summary>
    TiltX = 1,

    /// <summary>
    ///     How far it leans towards the user, in degrees from -90 to 90.
    /// </summary>
    TiltY = 2,

    /// <summary>
    ///     How far it's from the surface, from 0 to 1.
    /// </summary>
    Distance = 3,

    /// <summary>
    ///     How far it's turned around itself, in degrees from -180 to 179.9.
    /// </summary>
    Rotation = 4,

    /// <summary>
    ///     Its wheel or slider, from 0 to 1.
    /// </summary>
    Slider = 5,

    /// <summary>
    ///     How hard its barrel is squeezed, from 0 to 1.
    /// </summary>
    TangentialPressure = 6
}
