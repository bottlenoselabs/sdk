// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct PowerInfo
{
    public readonly PowerState State;

    public readonly int? Percent;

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
