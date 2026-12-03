// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Assetyard.Modeling.Blender;

/// <summary>
///     Any of the three axes, for settings that Blender has a checkbox per axis for.
/// </summary>
[Flags]
public enum Axes
{
    /// <summary>
    ///     No axis.
    /// </summary>
    None = 0,

    /// <summary>
    ///     The X axis.
    /// </summary>
    X = 1,

    /// <summary>
    ///     The Y axis.
    /// </summary>
    Y = 2,

    /// <summary>
    ///     The Z axis.
    /// </summary>
    Z = 4
}
