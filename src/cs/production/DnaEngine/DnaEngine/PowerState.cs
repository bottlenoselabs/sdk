// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public enum PowerState
{
    Unknown = 0,

    OnBattery = 1,

    NoBattery = 2,

    Charging = 3,

    Charged = 4
}
