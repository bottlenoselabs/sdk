// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Defines where a device gets its power from.
/// </summary>
[PublicAPI]
public enum PowerState
{
    /// <summary>
    ///     It isn't known.
    /// </summary>
    Unknown = 0,

    /// <summary>
    ///     From its battery.
    /// </summary>
    OnBattery = 1,

    /// <summary>
    ///     It's plugged in, and has no battery.
    /// </summary>
    NoBattery = 2,

    /// <summary>
    ///     It's plugged in, and its battery is charging.
    /// </summary>
    Charging = 3,

    /// <summary>
    ///     It's plugged in, and its battery is full.
    /// </summary>
    Charged = 4
}
