// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The power of the computer or phone that the application runs on. See <see cref="Application.GetPowerInfo" />.
/// </summary>
[PublicAPI]
public readonly record struct PowerInfo
{
    /// <summary>
    ///     Where it gets its power from.
    /// </summary>
    public readonly PowerState State;

    /// <summary>
    ///     How full the battery is, from 0 to 100, or <c>null</c> if that isn't known.
    /// </summary>
    public readonly int? Percent;

    /// <summary>
    ///     How long the battery lasts, or <c>null</c> if that isn't known.
    /// </summary>
    public readonly TimeSpan? TimeLeft;

    internal PowerInfo(
        PowerState state,
        int? percent,
        TimeSpan? timeLeft)
    {
        State = state;
        Percent = percent;
        TimeLeft = timeLeft;
    }
}
